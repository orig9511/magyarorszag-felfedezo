const fs = require('node:fs');
const path = require('node:path');
const Module = require('node:module');

const root = process.cwd();
const lock = JSON.parse(fs.readFileSync(path.join(root, 'package-lock.json'), 'utf8'));
const auditPath = process.argv[2];

if (!auditPath) throw new Error('Pass the npm audit JSON file path.');

const audit = JSON.parse(fs.readFileSync(auditPath, 'utf8'));
if (!audit.vulnerabilities || audit.error) {
  throw new Error(`npm audit did not return a usable report: ${JSON.stringify(audit.error ?? audit)}`);
}

const packages = lock.packages;
const frontend = packages['apps/frontend'];
if (!frontend || lock.lockfileVersion < 3) {
  throw new Error('Expected the apps/frontend workspace in an npm lockfile v3.');
}

function resolvePackage(from, name) {
  for (const directory of Module._nodeModulePaths(path.resolve(root, from))) {
    const candidate = path.relative(root, path.join(directory, name)).split(path.sep).join('/');
    if (packages[candidate]) return candidate;
  }
  return undefined;
}

const reachable = new Set();
const queue = ['apps/frontend'];
while (queue.length) {
  const location = queue.pop();
  if (reachable.has(location)) continue;
  reachable.add(location);

  const entry = packages[location];
  if (!entry) continue;

  const dependencies = {
    ...entry.dependencies,
    ...entry.optionalDependencies,
    ...(location === 'apps/frontend' ? entry.devDependencies : {}),
  };
  const optional = new Set(Object.keys(entry.optionalDependencies ?? {}));
  for (const name of Object.keys(dependencies)) {
    const resolved = resolvePackage(location, name);
    if (!resolved && !optional.has(name)) {
      throw new Error(`Could not resolve locked dependency ${name} from ${location}.`);
    }
    if (resolved) queue.push(resolved);
  }
}

const findings = Object.entries(audit.vulnerabilities)
  .filter(([, vulnerability]) => {
    if (!['high', 'critical'].includes(vulnerability.severity)) return false;
    if (!Array.isArray(vulnerability.nodes)) {
      throw new Error('npm audit returned a high/critical finding without affected node paths.');
    }
    return true;
  })
  .map(([name, vulnerability]) => ({
    name,
    severity: vulnerability.severity,
    nodes: (vulnerability.nodes ?? []).filter(location => reachable.has(path.posix.normalize(location))),
    advisories: (vulnerability.via ?? [])
      .filter(advisory => typeof advisory === 'object')
      .map(({ url, title }) => ({ url, title })),
  }))
  .filter(finding => finding.nodes.length > 0);

console.log(`Frontend lock graph: ${reachable.size} package paths; ${findings.length} high/critical findings.`);
if (findings.length) {
  console.error(JSON.stringify(findings, null, 2));
  process.exitCode = 1;
}
