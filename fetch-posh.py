"""Fetch the pinned Windows x64 prompt engine for the portable distribution."""
from pathlib import Path
from hashlib import sha256
from urllib.request import urlopen

VERSION = "v33.6.1"
HASH = "5d464e9f6eecfa1ef8ffc30d3d1673fdb7b5bacacfdf801354e0510dd4c3536f"
URL = f"https://github.com/JanDeDobbeleer/oh-my-posh/releases/download/{VERSION}/posh-windows-amd64.exe"
target = Path(__file__).resolve().parent / "src" / "oh-my-posh.exe"
if not target.exists() or sha256(target.read_bytes()).hexdigest() != HASH:
    with urlopen(URL, timeout=65) as response:
        data = response.read()
    if sha256(data).hexdigest() != HASH:
        raise SystemExit("Unexpected Oh My Posh package digest")
    target.write_bytes(data)
print(f"Verified Oh My Posh {VERSION}")
