import { dotnet } from './_framework/dotnet.js';

// Program.cs prints one "ignored-props: ..." line; show it on the page too. (No [JSExport] here:
// a multithreaded Mono build does not allow synchronous exports from the browser thread.)
const show = (text) => { document.getElementById('out').textContent = text; globalThis.__result = text; };
const log = console.log;
console.log = (...args) => {
  log(...args);
  const line = args.join(' ');
  if (line.startsWith('ignored-props: ')) {
    show(`OK crossOriginIsolated=${globalThis.crossOriginIsolated}\n` + line.substring(15).split(' | ').join('\n'));
  }
};
try {
  await dotnet.create().then(runtime => runtime.runMain());
} catch (e) {
  show('FAIL ' + e);
}
