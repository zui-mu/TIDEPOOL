import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { posix } from 'node:path';
import { parseArgs } from 'node:util';

function git(...args) {
  return execFileSync('git', args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 32 * 1024 * 1024 });
}

function commit(ref) {
  if (!ref) throw new Error('A base and head revision are required.');
  return git('rev-parse', '--verify', '--end-of-options', ref + '^{commit}').trim();
}

function inputs() {
  if (process.argv.length > 2) {
    const { values } = parseArgs({ options: {
      base: { type: 'string' }, head: { type: 'string' }, branch: { type: 'string' }, 'body-file': { type: 'string' },
    } });
    return { ...values, body: values['body-file'] ? readFileSync(values['body-file'], 'utf8') : undefined };
  }

  const event = JSON.parse(readFileSync(process.env.GITHUB_EVENT_PATH, 'utf8'));
  if (process.env.GITHUB_EVENT_NAME === 'pull_request') {
    const pr = event.pull_request;
    return { branch: pr.head.ref, base: pr.base.sha, head: process.env.GITHUB_SHA, body: pr.body ?? '' };
  }
  if (process.env.GITHUB_EVENT_NAME !== 'push' || !event.ref.startsWith('refs/heads/')) {
    throw new Error('Expected a branch push or pull_request event.');
  }
  const branch = event.ref.slice('refs/heads/'.length);
  const head = commit(event.after);
  let base = event.before;
  if (/^0+$/.test(base)) {
    const main = commit('refs/remotes/origin/' + event.repository.default_branch);
    base = git('merge-base', main, head).trim();
  }
  return { base, head, branch };
}

function validateDescription(template, body) {
  const headings = [...template.matchAll(/^## (.+)$/gm)].map(match => match[1].trim());
  if (headings.length !== 4) throw new Error('The PR template must contain four section headings.');
  const sections = [];
  let fence = '';
  for (const line of body.replace(/<!--[\s\S]*?(?:-->|$)/g, '').split(/\r?\n/)) {
    const marker = line.match(/^ {0,3}(`{3,}|~{3,})/);
    if (marker && !fence) {
      fence = marker[1];
      continue;
    }
    if (fence && line.trimEnd().trimStart().startsWith(fence) && /^\s*(`+|~+)\s*$/.test(line)) {
      fence = '';
      continue;
    }
    const heading = !fence && /^##[ \t]+(.+?)[ \t]*$/.exec(line);
    if (heading) sections.push({ title: heading[1], content: [] });
    else if (sections.length && line.trim()) sections.at(-1).content.push(line);
  }
  if (sections.length !== headings.length || headings.some((title, i) => sections[i].title !== title || !sections[i].content.length)) {
    throw new Error('Fill all four PR template sections in order: ' + headings.join(' | '));
  }
}

function importRoot(path) {
  const match = /^(TidePool\/Assets|TidePool\/Packages\/[^/]+|sources\/JigglePhysics)\/(.+)$/.exec(path);
  if (!match) return;
  // Unity ignores hidden files and folders ending in ~, including UPM Documentation~.
  if (match[2].split('/').some(part => part.startsWith('.') || part.endsWith('~') || part === 'CVS')) return;
  if (/\.tmp$/i.test(match[2])) return;
  return match[1];
}

function validateMetaPairs(base, head, paths) {
  const changed = git('diff', '--name-only', '--no-renames', '-z', base, head, '--').split('\0').filter(Boolean);
  const assets = new Set();
  for (const path of changed) {
    let asset = path.endsWith('.meta') ? path.slice(0, -5) : path;
    const root = importRoot(asset);
    if (!root) continue;
    while (asset !== root) {
      assets.add(asset);
      asset = posix.dirname(asset);
    }
  }
  const problems = [];
  for (const asset of assets) {
    const hasAsset = paths.has(asset);
    if (hasAsset !== paths.has(asset + '.meta')) {
      problems.push(hasAsset ? 'missing ' + asset + '.meta' : 'orphan ' + asset + '.meta');
    }
  }
  if (problems.length) throw new Error(problems.join('\n'));
}

function validateEnvironment(head, paths, files) {
  for (const path of paths) {
    const name = posix.basename(path);
    if (/^\.env(?:\.|$)/.test(name) && name !== '.env.example' && name !== '.env.sample') {
      throw new Error('Local environment file is tracked: ' + path);
    }
  }

  for (const path of ['mysql.json', 'TidePool/mysql.json']) {
    if (paths.has(path)) throw new Error('Local database configuration file is tracked: ' + path);
  }

  if (!files.has('.env.example')) throw new Error('Missing tracked .env.example');
  const assignments = git('show', head + ':.env.example')
    .split(/\r?\n/)
    .map(line => line.trim())
    .filter(line => line && !line.startsWith('#'))
    .sort();
  if (assignments.join('\n') !== 'TIDEPOOL_MYSQL_CONFIG=\nUNITY_EDITOR=') {
    throw new Error('.env.example must contain only blank UNITY_EDITOR and TIDEPOOL_MYSQL_CONFIG assignments');
  }
}

function validateBuildScenes(head, files) {
  const settings = git('show', head + ':TidePool/ProjectSettings/EditorBuildSettings.asset');
  // Unity writes m_Scenes as a top-level field with a two-space-indented YAML list.
  const list = settings.match(/^  m_Scenes:[ \t]*\r?\n([\s\S]*?)(?=^  \w+:|(?![\s\S]))/m)?.[1];
  const entries = list?.split(/^  - /m).slice(1) ?? [];
  let enabledCount = 0;
  for (const entry of entries) {
    const enabled = entry.match(/^enabled: ([01])[ \t]*\r?$/m)?.[1];
    if (enabled === '0') continue;
    const path = entry.match(/^    path: (Assets\/.+\.unity)\r?$/m)?.[1];
    const guid = entry.match(/^    guid: ([0-9a-f]{32})\r?$/m)?.[1];
    if (enabled !== '1' || !path || !guid) throw new Error('Invalid enabled scene entry in EditorBuildSettings.asset');
    enabledCount++;
    const asset = 'TidePool/' + path;
    if (!files.has(asset)) throw new Error('Enabled scene is missing: ' + path);
    if (!files.has(asset + '.meta')) throw new Error('Enabled scene .meta is missing: ' + path);
    const meta = git('show', head + ':' + asset + '.meta');
    const actualGuid = meta.match(/^guid: ([0-9a-f]{32})\r?$/m)?.[1];
    if (actualGuid !== guid) throw new Error('Enabled scene GUID mismatch: ' + path);
  }
  if (!enabledCount) throw new Error('EditorBuildSettings.asset must contain an enabled scene');
}

function validateAssetGuids(head) {
  // Inspect the reviewed revision, not the checkout. Only a top-level guid declares ownership.
  const lines = git('grep', '-I', '-z', '^guid:', head, '--', 'TidePool/Assets/*.meta');
  const owners = new Map();
  for (const line of lines.split('\n')) {
    const [source, declaration] = line.split('\0');
    const guid = /^guid:\s*([0-9a-f]{32})\s*$/i.exec(declaration)?.[1].toLowerCase();
    if (!guid) continue;
    const path = source.slice(head.length + 1);
    const previous = owners.get(guid);
    if (previous && previous !== path) {
      throw new Error('Duplicate Unity GUID ' + guid + ' in ' + previous + ' and ' + path);
    }
    owners.set(guid, path);
  }
}

function validateJigglePackage(head, files) {
  const name = 'com.gator-dragon-games.jigglephysics';
  const manifest = JSON.parse(git('show', head + ':TidePool/Packages/manifest.json'));
  const dependency = manifest.dependencies?.[name];
  const directory = typeof dependency === 'string' && dependency.startsWith('file:') ? dependency.slice(5) : '';
  const localManifest = posix.join('TidePool/Packages', directory, 'package.json');
  if (!directory || posix.isAbsolute(directory) || /^[a-z]:/i.test(directory) ||
      directory.includes('\\') || localManifest.startsWith('../')) {
    throw new Error('Jiggle Physics must use a repository-relative file: dependency');
  }
  if (!files.has(localManifest)) throw new Error('Jiggle Physics package manifest is missing: ' + localManifest);
  const localPackage = JSON.parse(git('show', head + ':' + localManifest));
  if (localPackage.name !== name) throw new Error('Jiggle Physics package name mismatch: ' + localManifest);
}

function check() {
  const run = inputs();
  const base = commit(run.base);
  const head = commit(run.head);
  const policy = git('show', head + ':CONTRIBUTING.md').match(/^```regex\r?\n([^\r\n]+)\r?\n```/m);
  if (!policy) throw new Error('Missing branch expression in CONTRIBUTING.md.');
  if (run.branch !== 'main' && (!run.branch || !new RegExp(policy[1]).test(run.branch))) {
    throw new Error('Invalid branch name: ' + JSON.stringify(run.branch));
  }
  if (run.body !== undefined) validateDescription(git('show', head + ':.github/PULL_REQUEST_TEMPLATE.md'), run.body);
  const paths = new Set();
  const files = new Set();
  for (const entry of git('ls-tree', '-rtz', head).split('\0').filter(Boolean)) {
    const path = entry.slice(entry.indexOf('\t') + 1);
    paths.add(path);
    if (entry.startsWith('100')) files.add(path);
  }
  validateEnvironment(head, paths, files);
  git('diff', '--check', base, head, '--');
  validateMetaPairs(base, head, paths);
  validateBuildScenes(head, files);
  validateAssetGuids(head);
  validateJigglePackage(head, files);
  git('lfs', 'fsck', '--pointers', '--dry-run', head);
  console.log('Repository checks passed for ' + run.branch + ' (' + base.slice(0, 8) + '..' + head.slice(0, 8) + ').');
}

try {
  check();
} catch (error) {
  console.error([error.message, error.stdout, error.stderr].filter(Boolean).join('\n').trim());
  process.exitCode = 1;
}
