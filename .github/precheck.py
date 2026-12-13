#!/usr/bin/env python3
"""Static pass before a push. Catches the two failures that cost runs:
 a symbol used but never declared, and a shell block in a workflow that does not parse.
Usage: precheck.py [base_commit]   (default: HEAD~1)"""
import re, subprocess, sys, tempfile, os, glob

base = sys.argv[1] if len(sys.argv) > 1 else "HEAD~1"
fails = []

if subprocess.run(["git", "rev-parse", "--verify", base + "^{commit}"],
                  capture_output=True).returncode != 0:
    print(f"precheck skipped: {base} is not available in this checkout (shallow clone)")
    sys.exit(0)

# 1. workflow shell blocks must parse
for wf in glob.glob(".github/workflows/*.yml"):
    src = open(wf).read()
    blocks, cur, indent = [], None, 0
    for line in src.splitlines():
        m = re.match(r"^(\s*)(?:-\s+)?run:\s*\|", line)
        if m:
            if cur: blocks.append("\n".join(cur))
            cur, indent = [], len(m.group(1))
            continue
        if cur is not None:
            if line.strip() == "" or len(line) - len(line.lstrip()) > indent:
                cur.append(line[indent + 2:] if len(line) > indent + 2 else "")
            else:
                blocks.append("\n".join(cur)); cur = None
    if cur: blocks.append("\n".join(cur))
    for i, b in enumerate(blocks):
        with tempfile.NamedTemporaryFile("w", suffix=".sh", delete=False) as f:
            f.write(b); path = f.name
        r = subprocess.run(["bash", "-n", path], capture_output=True, text=True)
        os.unlink(path)
        if r.returncode != 0:
            fails.append(f"{wf} run block {i+1} does not parse: {r.stderr.strip()[:300]}")

# 2. every bare symbol assigned or negated in new C# must be declared somewhere
diff = subprocess.run(["git", "diff", f"{base}..HEAD", "--", "*.cs"],
                      capture_output=True, text=True).stdout
added = [l[1:] for l in diff.splitlines() if l.startswith("+") and not l.startswith("+++")]
# string literals are text, not code: strip them so a label like " | cast=" is not read as a symbol
added = [re.sub(r'"(?:[^"\\]|\\.)*"', '""', l) for l in added]
pat = re.compile(r"(?:^|[^.\w])([a-z][A-Za-z0-9_]{3,})\s*=(?!=)|!\s*([a-z][A-Za-z0-9_]{3,})\b")
cands = set()
for l in added:
    for m in pat.finditer(l):
        cands.add(m.group(1) or m.group(2))
# C# keywords and built-in type aliases are never symbols that need a declaration. Without
# them "!string.IsNullOrEmpty(x)" reads as a use of a symbol called "string" and stops the run
# before Unity is even opened.
skip = {"this", "base", "true", "false", "null", "void", "var", "return", "else", "case",
        "using", "yield", "break", "catch", "while", "throw", "await", "async",
        "string", "int", "float", "bool", "double", "long", "char", "byte", "object",
        "decimal", "short", "uint", "ulong", "ushort", "sbyte", "dynamic", "nameof",
        "typeof", "sizeof", "default", "new", "is", "as", "in", "out", "ref", "params",
        "lock", "fixed", "goto", "checked", "unchecked", "stackalloc", "when", "and", "or",
        "not", "with", "get", "set", "record", "partial", "sealed", "override", "virtual",
        "abstract", "readonly", "const", "static", "public", "private", "internal", "protected",
        "foreach", "switch", "continue", "finally", "delegate", "event", "interface", "struct",
        "enum", "class", "namespace", "extern", "unsafe", "volatile", "implicit", "explicit"}
for c in sorted(cands - skip):
    decl = re.compile(r"(?:^|[\s(,])(?:public|private|internal|protected|static|readonly|const|\s)*[\w<>\[\],\.]+\s+" + re.escape(c) + r"\s*(?:[=;,){])", re.M)
    hits = subprocess.run(["grep", "-rEl", "--include=*.cs", r"\b" + c + r"\b", "unity/Assets"],
                          capture_output=True, text=True).stdout.split()
    ok = any(decl.search(open(h).read()) for h in hits)
    if not ok:
        fails.append(f"symbol '{c}' is used in the new code but declared nowhere in unity/Assets")

# 3. every Arabic word in a C# string must be in the HUD glyph atlas, or it is drawn as loose
# isolated letters (a word can even vanish). tools/ui_atlas.py adds the missing ones.
import json
def _is_ar(ch):
    o = ord(ch)
    return 0x0621 <= o <= 0x0652 or 0x0671 <= o <= 0x06D3 or o == 0x0640
_atlas = "unity/Assets/Resources/UiAtlas.json"
if os.path.exists(_atlas):
    _runs = {r["s"] for r in json.load(open(_atlas, encoding="utf-8"))["runs"]}
    _miss = set()
    for path in glob.glob("unity/Assets/Scripts/*.cs"):
        for lit in re.findall(r'"((?:[^"\\\n]|\\.)*)"', open(path, encoding="utf-8").read()):
            i = 0
            while i < len(lit):
                if _is_ar(lit[i]):
                    j = i
                    while j < len(lit) and _is_ar(lit[j]): j += 1
                    if lit[i:j] not in _runs: _miss.add(lit[i:j])
                    i = j
                else:
                    i += 1
    if _miss:
        fails.append("Arabic words missing from the HUD atlas (run tools/ui_atlas.py): " + " ".join(sorted(_miss))[:400])

if fails:
    print("PRECHECK FAILED")
    for f in fails: print(" -", f)
    sys.exit(1)
print("precheck ok: workflow shell parses, every new bare symbol has a declaration, every Arabic word is in the atlas")
