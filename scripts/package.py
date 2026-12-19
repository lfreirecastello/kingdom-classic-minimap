from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parent.parent
dist = root / "dist"
common = [
    "ClassicMinimap.dll",
    "ClassicMinimapInstaller.exe",
    "Mono.Cecil.dll",
    "Mono.Cecil-LICENSE.txt",
]
packages = {
    "ClassicMinimap-Windows.zip": common + ["install-windows.cmd", "uninstall-windows.cmd"],
    "ClassicMinimap-Linux.zip": common + ["ClassicMinimapInstaller.runtimeconfig.json", "linux.sh", "launch-linux.sh", "libunity-classic-compat.so"],
}
for name, files in packages.items():
    with ZipFile(dist / name, "w", ZIP_DEFLATED) as archive:
        for file in files:
            archive.write(dist / file, file)
        for file in ["README.md", "INSTALL.md", "TEST-RESULTS.md"]:
            archive.write(root / file, file)
    with ZipFile(dist / name) as archive:
        assert archive.testzip() is None
        print(f"{name}: {len(archive.namelist())} files, integrity verified")

with ZipFile(dist / "ClassicMinimap-Source.zip", "w", ZIP_DEFLATED) as archive:
    for directory in ["src", "scripts", "tests"]:
        for file in sorted((root / directory).glob("*")):
            if file.is_file():
                archive.write(file, str(file.relative_to(root)))
    for file in ["README.md", "INSTALL.md", "TEST-RESULTS.md"]:
        archive.write(root / file, file)
    for file in ["install-windows.cmd", "uninstall-windows.cmd", "linux.sh", "launch-linux.sh", "Mono.Cecil-LICENSE.txt"]:
        archive.write(dist / file, "dist/" + file)
with ZipFile(dist / "ClassicMinimap-Source.zip") as archive:
    assert archive.testzip() is None
    print(f"ClassicMinimap-Source.zip: {len(archive.namelist())} files, integrity verified")
