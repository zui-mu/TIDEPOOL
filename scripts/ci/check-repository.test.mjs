import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('./check-repository.mjs', import.meta.url));
const scene = 'Assets/Start.unity';
const sceneGuid = '1'.repeat(32);
const sceneSettings = 'TidePool/ProjectSettings/EditorBuildSettings.asset';
const packageName = 'com.gator-dragon-games.jigglephysics';
const packageManifest = 'TidePool/Packages/manifest.json';
const jiggleManifest = 'sources/JigglePhysics/package.json';
const envTemplate = 'UNITY_EDITOR=\nTIDEPOOL_MYSQL_CONFIG=\n';
const template = ['做了什么', '为什么这么做', '可观测的结果是什么', '有什么收益/风险']
  .map(title => '## ' + title + '\n\n<!-- 填写本段 -->\n').join('\n');

function fixture(t) {
  const temp = realpathSync(tmpdir());
  const cwd = mkdtempSync(join(temp, 'tidepool-ci-'));
  t.after(() => {
    assert.equal(dirname(realpathSync(cwd)), temp);
    rmSync(cwd, { recursive: true, force: true });
  });
  const git = (...args) => execFileSync('git', ['-c', 'core.hooksPath=.test-no-hooks', ...args], { cwd, encoding: 'utf8' }).trim();
  const write = (name, content) => {
    mkdirSync(dirname(join(cwd, name)), { recursive: true });
    writeFileSync(join(cwd, name), content);
  };
  const commit = () => {
    git('add', '-A');
    git('commit', '--quiet', '-m', 'fixture');
    return git('rev-parse', 'HEAD');
  };
  git('init', '-q', '-b', 'main');
  git('config', 'user.name', 'Test');
  git('config', 'user.email', 'test@example.invalid');
  git('config', 'commit.gpgsign', 'false');
  git('config', 'core.autocrlf', 'false');
  write('CONTRIBUTING.md', '```regex\n^(ci|fix)/[a-z]+$\n```\n');
  write('.github/PULL_REQUEST_TEMPLATE.md', template);
  write('TidePool/Assets/old.cs', '// old\n');
  write('TidePool/Assets/old.cs.meta', 'guid: 1\n');
  write('TidePool/' + scene, 'scene contents\n');
  write('TidePool/' + scene + '.meta', 'guid: ' + sceneGuid + '\n');
  write(sceneSettings, sceneList());
  write(packageManifest, JSON.stringify({ dependencies: { [packageName]: 'file:../../sources/JigglePhysics' } }));
  write(jiggleManifest, JSON.stringify({ name: packageName }));
  write(jiggleManifest + '.meta', 'guid: ' + '4'.repeat(32) + '\n');
  write('.env.example', envTemplate);
  write('.gitignore', readFileSync(new URL('../../.gitignore', import.meta.url)));
  const base = commit();
  const run = (args = ['--base', base, '--head', 'HEAD', '--branch', 'ci/check'], env = {}) => {
    const result = spawnSync(process.execPath, [script, ...args], { cwd, encoding: 'utf8', env: { ...process.env, ...env } });
    assert.ifError(result.error);
    return { status: result.status, output: result.stdout + result.stderr };
  };
  return { base, cwd, git, write, commit, run };
}

function sceneList(path = scene, guid = sceneGuid) {
  return [
    'EditorBuildSettings:',
    '  m_Scenes:',
    '  - enabled: 0',
    '    path: Assets/Disabled.unity',
    '    guid: ' + '2'.repeat(32),
    '  - enabled: 1',
    '    path: ' + path,
    '    guid: ' + guid,
    '  m_configObjects: {}',
    '',
  ].join('\n');
}

test('first branch push compares against its fork point and accepts paired asset renames', t => {
  const f = fixture(t);
  f.git('update-ref', 'refs/remotes/origin/main', f.base);
  f.git('mv', 'TidePool/Assets/old.cs', 'TidePool/Assets/new.cs');
  f.git('mv', 'TidePool/Assets/old.cs.meta', 'TidePool/Assets/new.cs.meta');
  f.write('TidePool/Packages/test/Documentation~/example.md', 'example\n');
  const head = f.commit();
  f.write('event.json', JSON.stringify({ ref: 'refs/heads/ci/check', before: '0'.repeat(40), after: head, repository: { default_branch: 'main' } }));
  const result = f.run([], { GITHUB_EVENT_NAME: 'push', GITHUB_EVENT_PATH: join(f.cwd, 'event.json') });
  assert.equal(result.status, 0, result.output);
  assert.ok(result.output.includes(f.base.slice(0, 8) + '..' + head.slice(0, 8)));
});

test('deleted assets, embedded package folders and local package files require their counterparts', t => {
  const f = fixture(t);
  f.git('rm', 'TidePool/Assets/old.cs');
  f.write('TidePool/Packages/test/Runtime/A.cs', '// demo\n');
  f.write('TidePool/Packages/test/Runtime/A.cs.meta', 'guid: 2\n');
  f.write('sources/JigglePhysics/Demo.md', 'demo\n');
  f.commit();
  const result = f.run();
  assert.equal(result.status, 1);
  assert.match(result.output, /orphan TidePool\/Assets\/old.cs.meta/);
  assert.match(result.output, /missing TidePool\/Packages\/test\/Runtime.meta/);
  assert.match(result.output, /missing sources\/JigglePhysics\/Demo.md.meta/);
});

test('rejects duplicate asset GUIDs, but ignores archived copies and serialized references', t => {
  const f = fixture(t);
  f.write('docs/archive/Start.unity.meta', 'guid: ' + sceneGuid + '\n');
  f.write('TidePool/Assets/entry.cs', '// script\n');
  f.write('TidePool/Assets/entry.cs.meta', 'guid: ' + 'a'.repeat(32) + '\n  guid: ' + sceneGuid + '\n');
  f.commit();
  const clean = f.run();
  assert.equal(clean.status, 0, clean.output);
  f.write('TidePool/Assets/entry.cs.meta', 'guid: ' + sceneGuid + '\n');
  f.commit();
  const duplicate = f.run();
  assert.equal(duplicate.status, 1);
  assert.match(duplicate.output, /Duplicate Unity GUID/);
  assert.match(duplicate.output, /Start\.unity\.meta/);
  assert.match(duplicate.output, /entry\.cs\.meta/);
});

test('PR body uses four filled template sections and treats code blocks as content', t => {
  const f = fixture(t);
  const body = template.replaceAll('<!-- 填写本段 -->', '记录结果。\n```md\n## example\n```');
  const check = (description, branch = 'fix/demo') => {
    f.write('event.json', JSON.stringify({ pull_request: { base: { sha: f.base }, head: { ref: branch }, body: description } }));
    return f.run([], { GITHUB_EVENT_NAME: 'pull_request', GITHUB_EVENT_PATH: join(f.cwd, 'event.json'), GITHUB_SHA: f.base });
  };
  const valid = check(body);
  assert.equal(valid.status, 0, valid.output);
  for (const invalid of [template, body.replace('为什么这么做', 'Summary'), body + '\n## Extra\nExtra content.']) {
    assert.match(check(invalid).output, /Fill all four/);
  }
  assert.match(check(body, 'agent/demo').output, /Invalid branch name/);
});

test('raw Git blobs with an LFS attribute and whitespace regressions both fail', t => {
  const f = fixture(t);
  f.write('bad.bin', 'raw data\n');
  f.commit();
  f.write('.gitattributes', '*.bin filter=lfs diff=lfs merge=lfs -text\n');
  f.git('add', '.gitattributes');
  f.git('commit', '--quiet', '-m', 'apply LFS without migrating blob');
  const lfs = f.run();
  assert.equal(lfs.status, 1, lfs.output);
  assert.match(lfs.output, /bad\.bin/);
  f.write('text.md', 'trailing space \n');
  f.commit();
  const whitespace = f.run();
  assert.equal(whitespace.status, 1);
  assert.match(whitespace.output, /trailing whitespace/);
});

test('checks enabled scene paths and GUIDs from the committed tree', t => {
  const f = fixture(t);
  assert.equal(f.run().status, 0);

  f.write(sceneSettings, sceneList('Assets/Missing.unity'));
  f.commit();
  const missing = f.run();
  assert.equal(missing.status, 1, missing.output);
  assert.match(missing.output, /Enabled scene is missing: Assets\/Missing\.unity/);

  f.write(sceneSettings, sceneList(scene, '3'.repeat(32)));
  f.commit();
  f.write(sceneSettings, sceneList());
  const wrongGuid = f.run();
  assert.equal(wrongGuid.status, 1, wrongGuid.output);
  assert.match(wrongGuid.output, /Enabled scene GUID mismatch: Assets\/Start\.unity/);

  f.git('rm', '--', 'TidePool/' + scene);
  f.write('TidePool/' + scene + '/asset.txt', 'a directory is not a scene\n');
  f.write('TidePool/' + scene + '/asset.txt.meta', 'guid: ' + '5'.repeat(32) + '\n');
  f.commit();
  const directory = f.run();
  assert.equal(directory.status, 1, directory.output);
  assert.match(directory.output, /Enabled scene is missing: Assets\/Start\.unity/);
});

test('resolves the project-local Jiggle Physics package and checks its name', t => {
  const f = fixture(t);
  f.write(packageManifest, JSON.stringify({ dependencies: { [packageName]: 'file:../../sources/missing' } }));
  f.commit();
  const missing = f.run();
  assert.equal(missing.status, 1, missing.output);
  assert.match(missing.output, /Jiggle Physics package manifest is missing/);

  f.write(packageManifest, JSON.stringify({ dependencies: { [packageName]: 'file:../../sources/JigglePhysics' } }));
  f.write(jiggleManifest, JSON.stringify({ name: 'com.example.another-package' }));
  f.commit();
  const wrongName = f.run();
  assert.equal(wrongName.status, 1, wrongName.output);
  assert.match(wrongName.output, /Jiggle Physics package name mismatch/);
});

test('allows the tracked environment template and rejects a force-added local environment file', t => {
  const f = fixture(t);
  f.write('TidePool/.env.local', 'UNITY_EDITOR=C:/example/editor.exe\n');
  assert.match(f.git('check-ignore', '--no-index', '--', 'TidePool/.env.local'), /\.env\.local/);
  assert.ok(f.git('ls-files', '--', '.env.example').includes('.env.example'));
  assert.equal(f.run().status, 0);

  f.git('add', '-f', '--', 'TidePool/.env.local');
  f.commit();
  const result = f.run();
  assert.equal(result.status, 1, result.output);
  assert.match(result.output, /Local environment file is tracked: TidePool\/\.env\.local/);
  assert.doesNotMatch(result.output, /C:\/example/);
});

test('rejects filled or missing environment templates without printing values', t => {
  const f = fixture(t);
  f.write('.env.example', envTemplate.replace('UNITY_EDITOR=', 'UNITY_EDITOR=example-local-value'));
  f.commit();
  const filled = f.run();
  assert.equal(filled.status, 1, filled.output);
  assert.match(filled.output, /must contain only blank UNITY_EDITOR and TIDEPOOL_MYSQL_CONFIG assignments/);
  assert.doesNotMatch(filled.output, /example-local-value/);

  f.git('rm', '--', '.env.example');
  f.commit();
  const missing = f.run();
  assert.equal(missing.status, 1, missing.output);
  assert.match(missing.output, /Missing tracked \.env\.example/);
});

test('rejects a copied local MySQL configuration without printing values', t => {
  const f = fixture(t);
  f.write('TidePool/mysql.json', '{"password":"example-local-value"}\n');
  assert.match(f.git('check-ignore', '--no-index', '--', 'TidePool/mysql.json'), /TidePool\/mysql\.json/);
  f.git('add', '-f', '--', 'TidePool/mysql.json');
  f.commit();
  const result = f.run();
  assert.equal(result.status, 1, result.output);
  assert.match(result.output, /Local database configuration file is tracked: TidePool\/mysql\.json/);
  assert.doesNotMatch(result.output, /example-local-value/);
});
