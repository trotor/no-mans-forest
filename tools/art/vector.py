"""Pictures drawn as SVG and rendered by headless Chrome, as the icon and the start page are."""
import math
import re
import subprocess
import tempfile
from pathlib import Path

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def render(svg, path):
    w, h = (math.ceil(float(v)) for v in re.search(r'width="(\d+)" height="(\d+)"', svg).groups())
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        page = Path(folder) / "page.html"
        page.write_text(f'<html><body style="margin:0;overflow:hidden;background:transparent">{svg}</body></html>')
        chrome = subprocess.Popen(
            [CHROME, "--headless=new", f"--user-data-dir={folder}/profile", "--hide-scrollbars", "--force-device-scale-factor=1",
             "--default-background-color=00000000", f"--window-size={w},{h}", f"--screenshot={path}", page.as_uri()],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            chrome.wait(30)
        except subprocess.TimeoutExpired:
            chrome.kill()  # it writes the picture and may then stay
