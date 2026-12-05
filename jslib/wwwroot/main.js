import { dotnet } from './_framework/dotnet.js';

const show = (text) => { document.getElementById('out').textContent = text; console.log(text); globalThis.__result = text; };
try {
  const runtime = await dotnet.create();
  await runtime.runMain();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  show('OK ' + exports.Exports.Run());
} catch (e) {
  show('FAIL ' + e);
}
