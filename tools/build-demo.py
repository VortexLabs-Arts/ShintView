import base64
import os
import re
import shutil
import subprocess
import sys

project = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../tests/ShintView.Demo")
target = os.path.abspath(sys.argv[1])
built = target + ".tmp"
for folder in (target, built):
    shutil.rmtree(folder, ignore_errors=True)
subprocess.run(["dotnet", "publish", "-c", "Release", "-o", built, "-v", "q"], cwd=project, check=True)

source = os.path.join(built, "wwwroot")
page = open(os.path.join(source, "index.html"), encoding="utf-8").read()
loader = re.search(r'_framework/(dotnet\.[a-z0-9]+\.js)" rel', page)[1]
used = page + open(os.path.join(source, "_framework", loader), encoding="utf-8").read()

# L'hébergeur refuse les dossiers en « _ » et les fichiers .dat : dossiers renommés, langues glissées dans le script de départ.
page = page.replace('href="_framework/', 'href="framework/')
page = re.sub(r'"(\./_(?:framework|content)/[^"]+)": "\./_(framework|content)/', r'"\1": "./\2/', page)
before, after = page.split('"integrity": {', 1)
page = before + '"integrity": {' + after.replace('"./_', '"./')
page = re.sub(r'\n    "\./main[^\n]*', "", page).replace('",\n  }', '"\n  }')
page = re.sub(r'src="main\.[a-z0-9]+\.js"', 'src="main.js"', page)

os.makedirs(target)
for folder, _, names in os.walk(source):
    for name in names:
        path = os.path.relpath(os.path.join(folder, name), source)
        if path.startswith("_") and name in used and name.endswith((".js", ".wasm")):
            copy = os.path.join(target, path[1:])
            os.makedirs(os.path.dirname(copy), exist_ok=True)
            shutil.copy(os.path.join(source, path), copy)

languages = next(name for name in os.listdir(os.path.join(source, "_framework")) if re.fullmatch(r"icudt_EFIGS\..*\.dat", name))
data = base64.b64encode(open(os.path.join(source, "_framework", languages), "rb").read()).decode()
open(os.path.join(target, "languages.js"), "w").write(f'export const languages = "{data}";\n')
open(os.path.join(target, "main.js"), "w").write("""import { dotnet } from './_framework/dotnet.js'
import { languages } from './languages.js'

// Avalonia ne lit que les touches : les lettres accentuées d'un clavier à l'écran n'en sont pas.
document.addEventListener('beforeinput', typed => {
  if (typed.inputType !== 'insertText' || !typed.data || typed.isComposing) return;
  typed.preventDefault();
  for (const step of ['compositionstart', 'compositionend'])
    typed.composedPath()[0].dispatchEvent(new CompositionEvent(step, { data: typed.data, bubbles: true, cancelable: true }));
}, true);

const bytes = Uint8Array.from(atob(languages), letter => letter.charCodeAt(0));
const runtime = await dotnet
  .withDiagnosticTracing(false)
  .withResourceLoader(type => type === 'globalization' ? Promise.resolve(new Response(bytes)) : undefined)
  .create();
await runtime.runMain(runtime.getConfig().mainAssemblyName, []);
""")
open(os.path.join(target, "index.html"), "w", encoding="utf-8").write(page)
shutil.rmtree(built)
