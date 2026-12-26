#!/usr/bin/env python3
"""Takes a picture of the game without opening a window, so the computer stays free for other work (Mac only).

    tools/picture.py /tmp/a.png --device iphone -- --mission=iskuosasto --touch-do=wait:1/shot
    tools/picture.py /tmp/b.png --window 1280x800 -- --mission=iskuosasto --demo=attack --screenshot-at=30

Godot has a windowless mode for the game view of its editor (--embedded). It draws as usual, but takes its size from the
editor over the debugger's connection: this script plays the editor's part and only tells the size. The game gets a home
folder of its own, so the player's settings and saves are neither read nor changed. Build the game first.
"""
import argparse
import os
import pathlib
import shutil
import socket
import struct
import subprocess
import sys
import tempfile
import threading

ROOT = pathlib.Path(__file__).resolve().parent.parent
DEVICES = {  # points, safe area (left, top, right, bottom), pixels to a point
    "iphone-se": ((667, 375), (0, 0, 0, 0), 2),
    "iphone": ((844, 390), (47, 0, 47, 21), 2),
    "iphone-max": ((956, 440), (62, 0, 62, 21), 2),
    "ipad": ((1180, 820), (0, 24, 0, 20), 2),
    "ipad-pro": ((1376, 1032), (0, 24, 0, 20), 2),
}


def packed(value):
    """A value in Godot's binary form (the types a size message needs)."""
    if isinstance(value, str):
        raw = value.encode()
        return struct.pack("<II", 4, len(raw)) + raw + b"\0" * (-len(raw) % 4)
    if isinstance(value, int):
        return struct.pack("<Ii", 2, value)
    if isinstance(value, tuple):
        return struct.pack("<Iii", 6, *value)  # Vector2i
    return struct.pack("<II", 28, len(value)) + b"".join(packed(v) for v in value)


def size_message(size):
    body = packed(["embed:window_size", 1, [size]])
    return struct.pack("<I", len(body)) + body


def serve(server, size):
    try:
        link, _ = server.accept()
        with link:
            link.sendall(size_message(size))
            while link.recv(65536):  # what the game reports to its editor is not needed
                pass
    except OSError:
        pass  # the game is gone, or never came


def main():
    argv = sys.argv[1:]
    cut = argv.index("--") if "--" in argv else len(argv)
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("out", type=pathlib.Path, help="the picture to write; its log goes beside it as .log")
    parser.add_argument("--device", choices=DEVICES, help="the touch view on this device")
    parser.add_argument("--scale", type=int, help="pixels to a point on the device (the App Store wants 3 for the iPhone)")
    parser.add_argument("--lang", choices=("fi", "en"), default="fi")
    parser.add_argument("--window", default="1280x800", help="without a device: the size of the mouse view")
    parser.add_argument("--progress", type=pathlib.Path, help="a progress.json to start with: what has been won and played")
    parser.add_argument("--timeout", type=float, default=40, help="seconds until the game is stopped")
    args = parser.parse_args(argv[:cut])
    if sys.platform != "darwin":
        parser.error("Godot's windowless mode is only on the Mac: use tools/run_game.sh -- --screenshot=…")
    game = [f"--lang={args.lang}", "--mute", f"--screenshot={args.out.resolve()}"]
    if args.device:
        points, safe, scale = DEVICES[args.device]
        scale = args.scale or scale
        size = (points[0] * scale, points[1] * scale)
        game += [f"--touch-points={points[0]}x{points[1]}", "--safe=" + ",".join(map(str, safe))]
    else:
        size = tuple(int(n) for n in args.window.split("x"))
    args.out.unlink(missing_ok=True)
    dotnet = pathlib.Path(shutil.which("dotnet") or "dotnet").resolve().parent
    with socket.create_server(("127.0.0.1", 0)) as server, tempfile.TemporaryDirectory() as home:
        if args.progress:
            user = pathlib.Path(home, "Library/Application Support/Godot/app_userdata/No Man's Forest")
            user.mkdir(parents=True)
            shutil.copy(args.progress, user / "progress.json")
        threading.Thread(target=serve, args=(server, size), daemon=True).start()
        command = [os.environ.get("GODOT", "godot-mono"), "--embedded", "--audio-driver", "Dummy",
                   "--remote-debug", f"tcp://127.0.0.1:{server.getsockname()[1]}", "--path", str(ROOT / "src/Nmf.Game"),
                   "--", *game, *argv[cut + 1:]]
        env = {**os.environ, "HOME": home, "DOTNET_ROOT": os.environ.get("DOTNET_ROOT", str(dotnet))}
        log = args.out.with_suffix(".log")
        with open(log, "w") as output:
            try:
                subprocess.run(command, stdin=subprocess.DEVNULL, stdout=output, stderr=output, env=env, timeout=args.timeout)
            except subprocess.TimeoutExpired:
                print(f"stopped after {args.timeout:.0f} s", file=sys.stderr)
    for line in log.read_text(errors="replace").splitlines():
        if "ERROR" in line or "Exception" in line:
            print(line, file=sys.stderr)
    if not args.out.exists():
        sys.exit(f"no picture: see {log}")
    print(f"{args.out} {size[0]}x{size[1]}")


if __name__ == "__main__":
    main()
