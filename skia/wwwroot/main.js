import { dotnet } from './_framework/dotnet.js';

const show = (text) => { document.getElementById('out').textContent = text; console.log(text); globalThis.__result = text; };
try {
  const runtime = await dotnet.create();
  await runtime.runMain();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  const png = exports.Exports.RenderPngBase64();
  document.getElementById('img').src = 'data:image/png;base64,' + png;
  show('OK ' + exports.Exports.Describe() + '; ' + exports.ZipExports.ZipRoundtrip());
} catch (e) {
  show('FAIL ' + e);
}
