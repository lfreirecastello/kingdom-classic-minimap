#!/usr/bin/env python3
"""Local, interactive smoke-test controls for the Kingdom Classic X11 window."""

import argparse
import ctypes
import ctypes.util
import os
from pathlib import Path
import re
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_GAME = Path.home() / ".local/share/Steam/steamapps/common/Kingdom"
WINDOW_ID = re.compile(r"0x[0-9a-fA-F]+")
GAME_NAMES = {"Kingdom", "Kingdom: Classic", "Kingdom Classic"}
GAME_EXECUTABLE_NAMES = {"Kingdom", "Kingdom.x86"}
KEYS = ("Left", "Right", "Up", "Down", "Return", "Escape", "space", "F8",
        "a", "d", "s", "w")


def command(*args):
    result = subprocess.run(args, text=True, capture_output=True, check=False)
    if result.returncode:
        raise RuntimeError(result.stderr.strip() or result.stdout.strip()
                           or f"{args[0]} exited with status {result.returncode}")
    return result.stdout


def windows():
    output = command("xprop", "-root", "_NET_CLIENT_LIST")
    return list(dict.fromkeys(int(value, 16) for value in WINDOW_ID.findall(output)))


def game_pids():
    pids = set()
    for process in Path("/proc").iterdir():
        if not process.name.isdecimal():
            continue
        try:
            executable = Path(os.readlink(process / "exe")).name
            process_name = (process / "comm").read_text().strip()
        except OSError:
            continue
        if executable in GAME_EXECUTABLE_NAMES or (
            process_name == "Kingdom.exe" and executable in {"wine-preloader", "wine64-preloader", "wine", "wine64"}
        ):
            pids.add(process.name)
    return pids


def game_windows():
    pids = game_pids()
    for window in windows():
        try:
            properties = command("xprop", "-id", hex(window), "_NET_WM_NAME", "WM_NAME", "_NET_WM_PID")
        except RuntimeError:
            continue  # Window may have closed during enumeration.
        names = set(re.findall(r'^(?:_NET_WM_NAME|WM_NAME)\([^)]*\) = "(.*)"$', properties, re.MULTILINE))
        pid_match = re.search(r"^_NET_WM_PID\(CARDINAL\) = (\d+)$", properties, re.MULTILINE)
        if not names.intersection(GAME_NAMES):
            continue
        # Unity 5 doesn't always publish _NET_WM_PID. Require a unique game
        # process when matching an old title-only window.
        if pid_match and pid_match.group(1) in pids:
            yield window, ", ".join(sorted(names)), pid_match.group(1)
        elif not pid_match and len(pids) == 1:
            yield window, ", ".join(sorted(names)), next(iter(pids))


def find_game():
    matches = list(game_windows())
    if len(matches) != 1:
        raise RuntimeError(f"Expected one Kingdom Classic window, found {len(matches)}.")
    return matches[0][0]


def active_window():
    output = command("xprop", "-root", "_NET_ACTIVE_WINDOW")
    match = WINDOW_ID.search(output)
    return int(match.group(), 16) if match else None


class Desktop:
    def __init__(self):
        self.x11 = ctypes.CDLL(ctypes.util.find_library("X11") or "libX11.so.6")
        self.xtest = ctypes.CDLL(ctypes.util.find_library("Xtst") or "libXtst.so.6")
        self.x11.XOpenDisplay.argtypes = [ctypes.c_char_p]
        self.x11.XOpenDisplay.restype = ctypes.c_void_p
        self.x11.XCloseDisplay.argtypes = [ctypes.c_void_p]
        self.x11.XSync.argtypes = [ctypes.c_void_p, ctypes.c_int]
        self.x11.XStringToKeysym.argtypes = [ctypes.c_char_p]
        self.x11.XStringToKeysym.restype = ctypes.c_ulong
        self.x11.XKeysymToKeycode.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        self.x11.XKeysymToKeycode.restype = ctypes.c_ubyte
        self.x11.XRaiseWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        self.x11.XSetInputFocus.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
        self.xtest.XTestQueryExtension.argtypes = [ctypes.c_void_p] + [ctypes.POINTER(ctypes.c_int)] * 4
        self.xtest.XTestFakeKeyEvent.argtypes = [ctypes.c_void_p, ctypes.c_uint, ctypes.c_int, ctypes.c_ulong]
        self.x11.XDefaultRootWindow.argtypes = [ctypes.c_void_p]
        self.x11.XDefaultRootWindow.restype = ctypes.c_ulong
        self.x11.XGetGeometry.argtypes = [
            ctypes.c_void_p, ctypes.c_ulong, ctypes.POINTER(ctypes.c_ulong),
            ctypes.POINTER(ctypes.c_int), ctypes.POINTER(ctypes.c_int),
            ctypes.POINTER(ctypes.c_uint), ctypes.POINTER(ctypes.c_uint),
            ctypes.POINTER(ctypes.c_uint), ctypes.POINTER(ctypes.c_uint),
        ]
        self.x11.XTranslateCoordinates.argtypes = [
            ctypes.c_void_p, ctypes.c_ulong, ctypes.c_ulong, ctypes.c_int, ctypes.c_int,
            ctypes.POINTER(ctypes.c_int), ctypes.POINTER(ctypes.c_int), ctypes.POINTER(ctypes.c_ulong),
        ]
        self.xtest.XTestFakeMotionEvent.argtypes = [
            ctypes.c_void_p, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_ulong
        ]
        self.xtest.XTestFakeButtonEvent.argtypes = [
            ctypes.c_void_p, ctypes.c_uint, ctypes.c_int, ctypes.c_ulong
        ]
        self.display = self.x11.XOpenDisplay(None)
        if not self.display:
            raise RuntimeError("Cannot open X11 display. Desktop access must be enabled for this session.")
        details = [ctypes.c_int() for _ in range(4)]
        if not self.xtest.XTestQueryExtension(self.display, *[ctypes.byref(item) for item in details]):
            self.close()
            raise RuntimeError("The X11 display does not expose XTEST.")

    def close(self):
        if self.display:
            self.x11.XCloseDisplay(self.display)
            self.display = None

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.close()

    def focus_game(self, window):
        if active_window() != window:
            self.x11.XRaiseWindow(self.display, window)
            self.x11.XSetInputFocus(self.display, window, 1, 0)
            self.x11.XSync(self.display, 0)
            time.sleep(.25)
        if active_window() != window:
            raise RuntimeError("Kingdom is not the active window. Refusing to send game input.")

    def click(self, window, x, y):
        root_window = ctypes.c_ulong()
        offset_x, offset_y = ctypes.c_int(), ctypes.c_int()
        width, height, border, depth = [ctypes.c_uint() for _ in range(4)]
        if not self.x11.XGetGeometry(self.display, window, ctypes.byref(root_window),
                                    ctypes.byref(offset_x), ctypes.byref(offset_y),
                                    ctypes.byref(width), ctypes.byref(height),
                                    ctypes.byref(border), ctypes.byref(depth)):
            raise RuntimeError("Cannot query game window size.")
        if not 0 <= x < width.value or not 0 <= y < height.value:
            raise RuntimeError("Click coordinates are outside the game window.")
        self.focus_game(window)
        target_x, target_y, child = ctypes.c_int(), ctypes.c_int(), ctypes.c_ulong()
        root = self.x11.XDefaultRootWindow(self.display)
        if not self.x11.XTranslateCoordinates(self.display, window, root, x, y,
                                               ctypes.byref(target_x), ctypes.byref(target_y),
                                               ctypes.byref(child)):
            raise RuntimeError("Cannot translate game coordinates.")
        self.xtest.XTestFakeMotionEvent(self.display, -1, target_x.value, target_y.value, 0)
        self.x11.XSync(self.display, 0)
        time.sleep(.1)
        if active_window() != window:
            raise RuntimeError("Kingdom lost focus before clicking.")
        try:
            self.xtest.XTestFakeButtonEvent(self.display, 1, 1, 0)
            self.x11.XSync(self.display, 0)
            time.sleep(.1)
        finally:
            self.xtest.XTestFakeButtonEvent(self.display, 1, 0, 0)
            self.x11.XSync(self.display, 0)

    def key(self, window, name, duration):
        self.focus_game(window)
        code = self.x11.XKeysymToKeycode(self.display, self.x11.XStringToKeysym(name.encode("ascii")))
        if not code:
            raise RuntimeError(f"Key unavailable on this keyboard: {name}")
        try:
            if not self.xtest.XTestFakeKeyEvent(self.display, code, 1, 0):
                raise RuntimeError(f"Key press failed: {name}")
            self.x11.XSync(self.display, 0)
            deadline = time.monotonic() + duration
            while time.monotonic() < deadline:
                if active_window() != window:
                    raise RuntimeError("Kingdom lost focus during keyboard input.")
                time.sleep(min(.1, max(0, deadline - time.monotonic())))
        finally:
            self.xtest.XTestFakeKeyEvent(self.display, code, 0, 0)
            self.x11.XSync(self.display, 0)


def screenshot(path):
    path = path.resolve()
    if path.suffix.lower() != ".png":
        raise RuntimeError("Use a .png filename for screenshots.")
    path.parent.mkdir(parents=True, exist_ok=True)
    window = find_game()
    command("import", "-window", hex(window), str(path))
    if not path.is_file() or not path.stat().st_size:
        raise RuntimeError("Screenshot capture did not produce an image.")
    print(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="action", required=True)
    subparsers.add_parser("probe", help="Check X11 and keyboard automation access.")
    subparsers.add_parser("windows", help="Find Kingdom Classic windows.")
    launch = subparsers.add_parser("launch", help="Launch Kingdom Classic through Steam, windowed.")
    launch.add_argument("--log", type=Path, default=ROOT / "test-artifacts/player.log")
    launch.add_argument("--wait", type=float, default=45)
    launch.add_argument("--width", type=int, default=1920)
    launch.add_argument("--height", type=int, default=1080)
    install = subparsers.add_parser("install", help="Install the current build into the Steam game directory.")
    install.add_argument("--game", type=Path, default=DEFAULT_GAME)
    capture = subparsers.add_parser("screenshot", help="Capture only the Kingdom Classic window.")
    capture.add_argument("path", type=Path)
    click = subparsers.add_parser("click", help="Click coordinates inside the Kingdom Classic window.")
    click.add_argument("x", type=int)
    click.add_argument("y", type=int)
    key = subparsers.add_parser("key", help="Hold one game key in the active Kingdom Classic window.")
    key.add_argument("name", choices=KEYS)
    key.add_argument("--seconds", type=float, default=.12)
    args = parser.parse_args()

    if args.action == "probe":
        with Desktop():
            windows()
            print("X11 display and XTEST available.")
    elif args.action == "windows":
        for window, name, pid in game_windows():
            print(f"{hex(window)} {name} (pid {pid})")
    elif args.action == "install":
        subprocess.run(["bash", str(ROOT / "dist/linux.sh"), "install", str(args.game)],
                       check=True)
    elif args.action == "launch":
        with Desktop():
            if list(game_windows()):
                raise RuntimeError("Kingdom Classic is already open.")
            log = args.log.resolve()
            log.parent.mkdir(parents=True, exist_ok=True)
            subprocess.Popen(["steam", "-applaunch", "368230", "-screen-fullscreen", "0",
                              "-screen-width", str(args.width), "-screen-height", str(args.height),
                              "-logFile", str(log)], start_new_session=True)
            deadline = time.monotonic() + args.wait
            while time.monotonic() < deadline:
                if list(game_windows()):
                    print("Kingdom Classic window detected.")
                    return
                time.sleep(1)
            raise RuntimeError(f"Kingdom Classic window did not appear. Check {log} and Steam logs.")
    elif args.action == "screenshot":
        screenshot(args.path)
    elif args.action == "click":
        with Desktop() as desktop:
            desktop.click(find_game(), args.x, args.y)
    elif args.action == "key":
        if not 0 < args.seconds <= 15:
            raise RuntimeError("Key duration must be more than zero and at most 15 seconds.")
        with Desktop() as desktop:
            desktop.key(find_game(), args.name, args.seconds)


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, OSError, subprocess.CalledProcessError) as error:
        print(f"Desktop test: {error}", file=sys.stderr)
        sys.exit(1)
