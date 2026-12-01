namespace VirtualDevices.App.Pages;

public static class PageHtml
{
    public const string Content = """
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Virtual Devices</title>
  <style>
    body { font-family: system-ui, sans-serif; margin: 0; color: #17202a; background: #f6f7f9; }
    header, main { max-width: 1180px; margin: 0 auto; padding: 20px; }
    header { display: flex; gap: 12px; align-items: center; justify-content: space-between; }
    h1 { font-size: 24px; margin: 0; }
    button, input, select, textarea { font: inherit; }
    button { border: 1px solid #b8c0cc; background: #fff; border-radius: 6px; padding: 8px 10px; cursor: pointer; }
    button.primary { background: #165dff; color: white; border-color: #165dff; }
    .grid { display: grid; grid-template-columns: 1fr 360px; gap: 16px; }
    .panel, .device { background: white; border: 1px solid #d8dee8; border-radius: 8px; padding: 14px; }
    .devices { display: grid; gap: 10px; }
    .device header { padding: 0; }
    .row { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
    .muted { color: #5d6b7c; font-size: 13px; }
    textarea { width: 100%; min-height: 130px; box-sizing: border-box; font-family: ui-monospace, monospace; }
    input, select { padding: 8px; border: 1px solid #b8c0cc; border-radius: 6px; }
    pre { background: #111827; color: #e5e7eb; padding: 10px; border-radius: 6px; overflow: auto; }
    @media (max-width: 900px) { .grid { grid-template-columns: 1fr; } }
  </style>
</head>
<body>
  <header>
    <h1>Virtual Devices</h1>
    <div class="row">
      <button onclick="seed()">Seed</button>
      <button onclick="reset(false)">Reset</button>
      <button onclick="exportScenario()">Export</button>
      <button class="primary" onclick="saveDevice()">Save Device</button>
    </div>
  </header>
  <p class="muted" style="max-width:1180px;margin:0 auto;padding:0 20px">Note: Delete removes a device here only. The session protocol has no removal frame, so a deleted device is not removed from the backend — it lingers in the backend inventory until cleared there.</p>
  <main class="grid">
    <section class="devices" id="devices"></section>
    <aside class="panel">
      <div class="row">
        <input id="sourceId" placeholder="sourceId">
        <select id="deviceType">
          <option>Light</option><option>Switch</option><option>Outlet</option><option>Sensor</option><option>Climate</option>
          <option>Cover</option><option>Lock</option><option>Fan</option><option>SmokeDetector</option><option>SmokeCoDetector</option>
          <option>CarbonMonoxideDetector</option><option>GasDetector</option><option>Valve</option><option>Siren</option>
          <option>Humidifier</option><option>WaterHeater</option><option>Vacuum</option><option>MediaPlayer</option>
          <option>AlarmControlPanel</option><option>SceneController</option><option>Camera</option>
        </select>
      </div>
      <p><input id="friendlyName" placeholder="Friendly name" style="width:100%;box-sizing:border-box"></p>
      <p><label><input id="online" type="checkbox" checked> Online</label></p>
      <p class="muted">State JSON</p>
      <textarea id="state">{ "state": "OFF" }</textarea>
      <p class="muted">Scenario import/export JSON</p>
      <textarea id="scenario"></textarea>
      <p><button onclick="importScenario()">Import Scenario</button></p>
    </aside>
  </main>
<script>
const $ = id => document.getElementById(id);
async function api(path, opts) {
  const res = await fetch(path, { headers: { 'content-type': 'application/json' }, ...opts });
  if (!res.ok) throw new Error(await res.text());
  const text = await res.text();
  return text ? JSON.parse(text) : null;
}
const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
const json = value => esc(JSON.stringify(value, null, 2));
async function load() {
  const devices = await api('/api/devices');
  $('devices').innerHTML = devices.map(d => `<article class="device" data-id="${esc(d.sourceId)}">
    <header><strong>${esc(d.friendlyName)}</strong><span class="muted">${esc(d.sourceId)} · ${esc(d.deviceType)} · ${d.online ? 'online' : 'offline'}</span></header>
    <pre>${json(d.state)}</pre>
    <div class="row">
      <button data-op="edit">Edit</button>
      <button data-op="toggle" data-online="${!d.online}">${d.online ? 'Offline' : 'Online'}</button>
      <button data-op="remove">Delete</button>
    </div>
    ${d.deviceType === 'SceneController' ? `<div class="row">
      <input data-role="action" placeholder="action e.g. 1_single" style="flex:1">
      <button data-op="fire">Fire action</button>
    </div>` : ''}
    <p class="muted">Last commands</p>
    <pre>${json(d.recentCommands || [])}</pre>
  </article>`).join('');
}
$('devices').addEventListener('click', event => {
  const button = event.target.closest('button[data-op]');
  const card = button && button.closest('article[data-id]');
  if (!card) return;
  const id = card.dataset.id;
  switch (button.dataset.op) {
    case 'edit': edit(id); break;
    case 'toggle': toggle(id, button.dataset.online === 'true'); break;
    case 'remove': removeDevice(id); break;
    case 'fire': fireAction(id, card.querySelector('input[data-role="action"]').value); break;
  }
});
async function edit(id) {
  const d = await api('/api/devices/' + encodeURIComponent(id));
  $('sourceId').value = d.sourceId; $('friendlyName').value = d.friendlyName; $('deviceType').value = d.deviceType; $('online').checked = d.online;
  $('state').value = JSON.stringify(d.state, null, 2);
}
async function saveDevice() {
  const body = { sourceId: $('sourceId').value, friendlyName: $('friendlyName').value, deviceType: $('deviceType').value, online: $('online').checked, state: JSON.parse($('state').value || '{}') };
  const exists = $('sourceId').value && await fetch('/api/devices/' + encodeURIComponent($('sourceId').value)).then(r => r.ok);
  await api(exists ? '/api/devices/' + encodeURIComponent(body.sourceId) : '/api/devices', { method: exists ? 'PUT' : 'POST', body: JSON.stringify(body) });
  await load();
}
async function toggle(id, online) { await api('/api/devices/' + encodeURIComponent(id) + '/availability', { method: 'PATCH', body: JSON.stringify({ online }) }); await load(); }
async function fireAction(id, action) { if (!action) return; await api('/api/devices/' + encodeURIComponent(id) + '/actions', { method: 'POST', body: JSON.stringify({ action }) }); }
async function removeDevice(id) { await api('/api/devices/' + encodeURIComponent(id), { method: 'DELETE' }); await load(); }
async function seed() { await api('/api/seed', { method: 'POST', body: '{}' }); await load(); }
async function reset(seed) { await api('/api/reset?seed=' + seed, { method: 'POST', body: '{}' }); await load(); }
async function exportScenario() { $('scenario').value = JSON.stringify(await api('/api/scenarios/export'), null, 2); }
async function importScenario() { await api('/api/scenarios/import', { method: 'POST', body: $('scenario').value }); await load(); }
const es = new EventSource('/api/events');
['device.created','device.updated','device.deleted','device.stateChanged','device.availabilityChanged'].forEach(e => es.addEventListener(e, load));
load();
</script>
</body>
</html>
""";
}
