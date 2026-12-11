'use strict';

const http = require('node:http');
const path = require('node:path');
const projects = require('./projects.json');

const categories = [
  { kind: 'background', directory: 'backgrounds/', formats: ['png', 'jpg', 'jpeg'] },
  { kind: 'bgm', directory: 'audio/bgm/', formats: ['mp3', 'wav', 'ogg'] },
  { kind: 'sfx', directory: 'audio/sfx/', formats: ['mp3', 'wav', 'ogg'] }
];

async function listCategory(cos, project, category) {
  const prefix = project.prefix + category.directory;
  const entries = new Map();
  const markers = new Set();
  let marker;
  for (;;) {
    const page = await cos.getBucket({
      Bucket: project.bucket, Region: project.region, Prefix: prefix, Marker: marker, MaxKeys: 1000
    });
    const objects = page.Contents || [];
    for (const { Key: key } of objects) {
      if (!key.startsWith(prefix) || key.endsWith('/')) continue;
      const relative = key.slice(project.prefix.length);
      const segments = relative.split('/');
      if (segments.some(segment => segment === '.' || segment === '..' || segment === '')) continue;
      const filename = segments[segments.length - 1];
      const extension = path.posix.extname(filename);
      const format = extension.slice(1).toLowerCase();
      if (!category.formats.includes(format)) continue;
      const name = filename.slice(0, -extension.length);
      if (name.length === 0 || name !== name.trim() || /[/\\:|(),;&\u0000-\u001f]/.test(name)) continue;
      if (category.kind === 'bgm' && ['stop', 'pause', 'resume'].includes(name.toLowerCase())) continue;

      const url = project.downloadBase + segments.map(encodeURIComponent).join('/');
      if (entries.has(name) && entries.get(name).url !== url) {
        const error = new Error(`${category.directory} 下存在同名素材「${name}」，请修改其中一个文件名。`);
        error.catalogConflict = true;
        throw error;
      }
      entries.set(name, { kind: category.kind, name, format, url });
    }

    if (String(page.IsTruncated) !== 'true') break;
    marker = page.NextMarker || objects[objects.length - 1]?.Key;
    if (!marker || markers.has(marker)) throw new Error('Invalid COS pagination marker');
    markers.add(marker);
  }
  return [...entries.values()].sort((a, b) => a.name < b.name ? -1 : a.name > b.name ? 1 : 0);
}

function scfCos(request) {
  // SCF injects these temporary execution-role credentials into Web Function requests.
  const { 'x-scf-secret-id': SecretId, 'x-scf-secret-key': SecretKey, 'x-scf-session-token': SecurityToken } = request.headers;
  if (process.env.TENCENTCLOUD_RUNENV !== 'SCF' || !SecretId || !SecretKey || !SecurityToken) {
    throw new Error('SCF execution role credentials unavailable');
  }
  const COS = require('cos-nodejs-sdk-v5');
  return new COS({ SecretId, SecretKey, SecurityToken, Timeout: 5000 });
}

function createServer({ makeCos = scfCos, origins = [] } = {}) {
  const allowedOrigins = new Set(origins);
  return http.createServer(async (request, response) => {
    response.setHeader('Cache-Control', 'no-store');
    response.setHeader('Vary', 'Origin');
    function send(code, data) {
      response.writeHead(code, { 'Content-Type': 'application/json; charset=utf-8' });
      response.end(JSON.stringify(data));
    }

    const origin = request.headers.origin;
    if (origin && !allowedOrigins.has(origin)) return send(403, { error: 'Editor origin is not configured.' });
    if (origin) response.setHeader('Access-Control-Allow-Origin', origin);

    if (request.method === 'OPTIONS') {
      response.writeHead(204, {
        Allow: 'GET, OPTIONS',
        'Access-Control-Allow-Methods': 'GET, OPTIONS',
        'Access-Control-Allow-Headers': 'X-Unity-Version, Content-Type'
      });
      return response.end();
    }
    if (request.method !== 'GET') {
      response.setHeader('Allow', 'GET, OPTIONS');
      return send(405, { error: 'Method not allowed.' });
    }
    if (!request.url?.startsWith('/')) return send(404, { error: 'Unknown endpoint.' });
    const target = new URL('http://localhost' + request.url);
    const ids = target.searchParams.getAll('projectId');
    if (target.pathname !== '/' || ids.length !== 1 || !Object.hasOwn(projects, ids[0])) {
      return send(404, { error: 'Unknown project or endpoint.' });
    }

    const projectId = ids[0];
    try {
      const cos = makeCos(request);
      const lists = await Promise.all(categories.map(category => listCategory(cos, projects[projectId], category)));
      send(200, { schema: 'vn-story-assets/v1', projectId, assets: lists.flat() });
    } catch (error) {
      if (error.catalogConflict) return send(409, { error: error.message });
      console.error('COS catalog failed', projectId, error.code || error.name);
      send(502, { error: 'Could not read the configured COS directories.' });
    }
  });
}

if (require.main === module) {
  const origins = (process.env.EDITOR_ORIGINS || '').split(',').map(origin => origin.trim()).filter(Boolean);
  createServer({ origins }).listen(9000, '0.0.0.0');
}

module.exports = { createServer };
