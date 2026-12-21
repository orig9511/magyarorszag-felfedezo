#!/usr/bin/env bash
set -euo pipefail

output_directory="${1:-.local/tls}"
certificate="$output_directory/localhost.crt"
private_key="$output_directory/localhost.key"

if [[ -e "$certificate" || -e "$private_key" ]]; then
  echo "Refusing to overwrite an existing local TLS certificate or key." >&2
  exit 1
fi

command -v openssl >/dev/null
mkdir -p "$output_directory"
umask 077
openssl req -x509 -newkey rsa:3072 -sha256 -nodes -days 30 \
  -keyout "$private_key" \
  -out "$certificate" \
  -subj "/CN=localhost" \
  -addext "subjectAltName=DNS:localhost,DNS:admin.localhost,IP:127.0.0.1"
chmod 600 "$private_key"
chmod 644 "$certificate"
echo "Local-only self-signed certificate created in $output_directory."
