"""Validate deployment inputs without displaying environment values."""
import configparser
import ipaddress
import json
import os
from pathlib import Path
import re
import sys


class ConfigError(Exception):
    pass


def require(condition, message):
    if not condition:
        raise ConfigError(message)


def private_file(path):
    require(
        not path.is_symlink() and path.is_file() and path.stat().st_uid == os.getuid()
        and path.stat().st_mode & 0o777 == 0o600 and path.stat().st_size,
        "Expected an owner-owned nonempty mode-0600 configuration file.",
    )
    return path


def env_entries(path):
    settings = {}
    for line in private_file(path).read_text().splitlines():
        if not line or line.startswith("#"):
            continue
        key, separator, value = line.partition("=")
        require(separator and re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", key) and key not in settings,
                "Invalid or duplicate environment assignment.")
        settings[key] = value
    return settings


def connection(path, role, certificate):
    entries = env_entries(path)
    require(set(entries) == {"ConnectionStrings__Momap"}, "Service env file must contain only the connection string.")
    value = entries["ConnectionStrings__Momap"]
    require(len(value) > 2 and value.startswith("'") and value.endswith("'"),
            "The connection string must be enclosed in single quotes for Compose.")
    value = value[1:-1]
    require("'" not in value and "\\" not in value, "Use a generated password without apostrophes or backslashes.")
    fields = {}
    for part in value.split(";"):
        key, separator, field = part.partition("=")
        key = key.strip().lower()
        require(separator and field and key not in fields, "Invalid or duplicate connection-string assignment.")
        fields[key] = field
    required = {"host", "port", "database", "username", "password", "ssl mode", "search path"}
    require(required <= fields.keys() <= required | {"root certificate"}, "Unexpected connection-string keys.")
    require(re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9.-]*", fields["host"])
            and re.fullmatch(r"[a-zA-Z0-9_]+", fields["database"]), "Expected one TLS hostname and database.")
    require(fields["port"] == "5432", "Use the direct or session endpoint on port 5432.")
    require(re.fullmatch(rf"momap_staging_{role}(?:\.[a-z0-9]+)?", fields["username"]),
            "Wrong login for the service env file.")
    require(fields["ssl mode"].lower() == "verifyfull", "Npgsql certificate and hostname verification are required.")
    require(re.fullmatch(r"momap_staging,[a-z_][a-z_0-9]*", fields["search path"]),
            "The search path must start with the private schema followed by the extension schema.")
    require(fields.get("root certificate") == ("/run/momap/supabase-ca.crt" if certificate else None),
            "The private provider CA and container root certificate settings disagree.")
    return fields


def settings(root, sha):
    work = root / "private"
    env = env_entries(work / f"{sha}.compose.env")
    keys = {
        "MOMAP_RELEASE_TAG", "MOMAP_RUNTIME_ENV_FILE", "MOMAP_MIGRATION_ENV_FILE", "MOMAP_API_PORT",
        "MOMAP_ALLOWED_ORIGINS", "MOMAP_ADMIN_ORIGINS", "MOMAP_AUTH_COOKIE_SAMESITE",
        "MOMAP_TRUST_FORWARDED_HEADERS", "MOMAP_FORWARDED_PROXY",
    }
    require(keys == set(env), "Release env file has missing or unexpected settings.")
    require(env["MOMAP_RELEASE_TAG"] == sha, "Release tag is not the reviewed SHA.")
    require(env["MOMAP_ALLOWED_ORIGINS"] == "https://momap.online"
            and env["MOMAP_ADMIN_ORIGINS"] == "https://admin.momap.online", "Staging origins must match the two approved hostnames.")
    require(env["MOMAP_AUTH_COOKIE_SAMESITE"] == "Lax" and env["MOMAP_API_PORT"] == "5278",
            "The staging cookie policy and loopback port must match the Nginx ingress configuration.")
    forwarding = env["MOMAP_TRUST_FORWARDED_HEADERS"]
    proxy = env["MOMAP_FORWARDED_PROXY"]
    require(forwarding in {"true", "false"} and (forwarding == "true") == bool(proxy),
            "Enable forwarding only with an exact verified proxy IP.")
    if proxy:
        ipaddress.ip_address(proxy)
    for service in ("RUNTIME", "MIGRATION"):
        expected = work / f"{service.lower()}.env"
        require(env[f"MOMAP_{service}_ENV_FILE"] == str(expected), "Service env file must be in the private directory.")
    runtime = connection(work / "runtime.env", "runtime", (work / "supabase-ca.crt").is_file())
    migration = connection(work / "migration.env", "migrate", (work / "supabase-ca.crt").is_file())
    for name in ("host", "port", "database", "search path"):
        require(runtime[name] == migration[name], "Runtime and migration targets must match.")
    require(runtime["password"] != migration["password"], "Use different passwords for the two roles.")
    return env, runtime, migration


def validate_compose(config, sha, env):
    services = config["services"]
    require(set(services) == {"api", "worker", "migrate"}, "Unexpected staging services.")
    for name, service in services.items():
        require(service["image"] == f"momap/{name}:{sha}", "Unexpected staging image tag.")
        require(not service.get("privileged") and not service.get("network_mode"), "Unsafe service configuration.")
    api, worker, migrate = (services[name] for name in ("api", "worker", "migrate"))
    ports = api.get("ports", [])
    require(len(ports) == 1 and ports[0]["host_ip"] == "127.0.0.1" and ports[0]["target"] == 8080
            and str(ports[0]["published"]) == env["MOMAP_API_PORT"], "The API must publish loopback only.")
    require(not worker.get("ports") and not migrate.get("ports"), "The worker or migrator must not publish ports.")
    require(migrate.get("profiles") == ["migration"], "Missing explicit migration profile.")
    for key in ("Momap__DataEngine__Enabled", "Momap__DataEngine__NetworkFetchEnabled",
                "Momap__DataEngine__FixtureModeEnabled", "MOMAP_SCRAPING_NETWORK_ENABLED"):
        require(worker["environment"].get(key) == "false", "Staging worker acquisition must remain disabled.")
    require(api["environment"].get("MOMAP_ALLOWED_ORIGINS") == env["MOMAP_ALLOWED_ORIGINS"]
            and api["environment"].get("MOMAP_ADMIN_ORIGINS") == env["MOMAP_ADMIN_ORIGINS"],
            "Rendered origins do not match approved staging origins.")
    require(api["environment"].get("MOMAP_AUTH_COOKIE_SAMESITE") == "Lax", "Wrong staging cookie policy.")


def validate_service(root, role, fields):
    cfg = configparser.ConfigParser(interpolation=None, strict=True)
    cfg.read(private_file(root / "private" / "pg_service.conf"))
    settings = cfg[f"momap_{role}"]
    for service_key, connection_key in (("host", "host"), ("port", "port"), ("dbname", "database"), ("user", "username")):
        require(settings.get(service_key) == fields[connection_key], "The libpq service differs from the Compose database target.")
    require(not set(settings) - {"host", "port", "dbname", "user", "sslmode", "sslrootcert"},
            "The libpq service contains unexpected settings.")
    require(settings.get("sslmode") == "verify-full", "libpq must verify the database hostname.")


def validate_restore(root, migration):
    cfg = configparser.ConfigParser(interpolation=None, strict=True)
    cfg.read(private_file(root / "private" / "pg_service.conf"))
    restore = cfg["momap_restore"]
    require(not set(restore) - {"host", "port", "dbname", "user", "sslmode", "sslrootcert"},
            "The restore service contains unexpected settings.")
    require(re.fullmatch(r"momap_(test|restore)_[a-zA-Z0-9_]+", restore.get("dbname", ""))
            and restore.get("dbname") != migration["database"]
            and restore.get("host") and restore.get("port") == "5432"
            and re.fullmatch(r"momap_staging_migrate(?:\.[a-z0-9]+)?", restore.get("user", ""))
            and restore.get("sslmode") == "verify-full",
            "Restore requires a separate disposable database and verified TLS.")


try:
    operation, root, sha, *options = sys.argv[1:]
    root = Path(root)
    env, runtime, migration = settings(root, sha)
    if operation == "files":
        print(env["MOMAP_API_PORT"])
    elif operation == "compose":
        validate_compose(json.load(sys.stdin), sha, env)
    elif operation == "service" and options in (["runtime"], ["migrate"]):
        validate_service(root, options[0], runtime if options[0] == "runtime" else migration)
    elif operation == "service" and options == ["restore"]:
        validate_restore(root, migration)
    else:
        raise ConfigError("Invalid validation operation.")
except ConfigError as error:
    print(error, file=sys.stderr)
    sys.exit(3)
except (OSError, ValueError, KeyError, TypeError, configparser.Error):
    print("Could not validate staging configuration.", file=sys.stderr)
    sys.exit(3)
