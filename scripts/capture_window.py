"""Capture a Windows app window to a PNG for README screenshots.

Usage: python scripts/capture_window.py <window-title-substring> <output.png> [width height]
The optional width/height resizes the window first (useful for responsive checks).
"""

import ctypes
import sys
import time
from pathlib import Path

from PIL import Image, ImageGrab

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
gdi32 = ctypes.windll.gdi32
try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    user32.SetProcessDPIAware()


def find_window(title_part: str) -> int:
    found = []

    def is_fretloom_process(hwnd) -> bool:
        pid = ctypes.c_ulong()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        handle = kernel32.OpenProcess(0x1000, False, pid.value)  # PROCESS_QUERY_LIMITED_INFORMATION
        if not handle:
            return False
        try:
            size = ctypes.c_ulong(512)
            buffer = ctypes.create_unicode_buffer(512)
            if not kernel32.QueryFullProcessImageNameW(handle, 0, buffer, ctypes.byref(size)):
                return False
            return buffer.value.lower().endswith("fretloom.desktop.exe")
        finally:
            kernel32.CloseHandle(handle)

    @ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
    def callback(hwnd, _lparam):
        length = user32.GetWindowTextLengthW(hwnd)
        if length:
            buffer = ctypes.create_unicode_buffer(length + 1)
            user32.GetWindowTextW(hwnd, buffer, length + 1)
            if (
                title_part.lower() in buffer.value.lower()
                and user32.IsWindowVisible(hwnd)
                and is_fretloom_process(hwnd)
            ):
                found.append(hwnd)
        return True

    user32.EnumWindows(callback, 0)
    if not found:
        return 0
    # Prefer the largest visible window (tooltips/popups can share the title prefix).
    best, best_area = found[0], 0
    for candidate in found:
        rect = (ctypes.c_long * 4)()
        user32.GetWindowRect(candidate, ctypes.byref(rect))
        area = max(0, rect[2] - rect[0]) * max(0, rect[3] - rect[1])
        if area > best_area:
            best, best_area = candidate, area
    return best


def capture_printwindow(hwnd: int, width: int, height: int) -> Image.Image | None:
    """Render the window through DWM, so overlapping windows do not pollute the shot."""
    hdc = user32.GetWindowDC(hwnd)
    mem_dc = gdi32.CreateCompatibleDC(hdc)
    bitmap = gdi32.CreateCompatibleBitmap(hdc, width, height)
    old = gdi32.SelectObject(mem_dc, bitmap)
    try:
        # PW_RENDERFULLCONTENT = 0x2
        ok = user32.PrintWindow(hwnd, mem_dc, 2)
        if not ok:
            return None

        class BITMAPINFOHEADER(ctypes.Structure):
            _fields_ = [
                ("biSize", ctypes.c_uint32),
                ("biWidth", ctypes.c_int32),
                ("biHeight", ctypes.c_int32),
                ("biPlanes", ctypes.c_uint16),
                ("biBitCount", ctypes.c_uint16),
                ("biCompression", ctypes.c_uint32),
                ("biSizeImage", ctypes.c_uint32),
                ("biXPelsPerMeter", ctypes.c_int32),
                ("biYPelsPerMeter", ctypes.c_int32),
                ("biClrUsed", ctypes.c_uint32),
                ("biClrImportant", ctypes.c_uint32),
            ]

        info = BITMAPINFOHEADER()
        info.biSize = ctypes.sizeof(BITMAPINFOHEADER)
        info.biWidth = width
        info.biHeight = -height  # top-down
        info.biPlanes = 1
        info.biBitCount = 32
        info.biCompression = 0
        buffer = ctypes.create_string_buffer(width * height * 4)
        lines = gdi32.GetDIBits(mem_dc, bitmap, 0, height, buffer, ctypes.byref(info), 0)
        if not lines:
            return None
        image = Image.frombuffer("RGBA", (width, height), buffer, "raw", "BGRA", 0, 1).convert("RGB")
        # A fully black render usually means the GPU surface could not be read.
        extrema = image.convert("L").getextrema()
        if extrema[1] < 8:
            return None
        return image
    finally:
        gdi32.SelectObject(mem_dc, old)
        gdi32.DeleteObject(bitmap)
        gdi32.DeleteDC(mem_dc)
        user32.ReleaseDC(hwnd, hdc)


def main():
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    title_part, output = sys.argv[1], sys.argv[2]
    hwnd = find_window(title_part)
    if not hwnd:
        raise SystemExit(f"window not found: {title_part}")
    if len(sys.argv) >= 5:
        width, height = int(sys.argv[3]), int(sys.argv[4])
        dpi = user32.GetDpiForWindow(hwnd) or 96
        scale = dpi / 96.0
        phys_w, phys_h = int(width * scale), int(height * scale)
        user32.ShowWindow(hwnd, 9)
        user32.SetWindowPos(hwnd, 0, int(30 * scale), int(30 * scale), phys_w, phys_h, 0x0004 | 0x0010)
        time.sleep(1.5)
    user32.ShowWindow(hwnd, 9)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.8)
    rect = (ctypes.c_long * 4)()
    user32.GetWindowRect(hwnd, ctypes.byref(rect))
    left, top, right, bottom = rect
    width, height = right - left, bottom - top
    image = capture_printwindow(hwnd, width, height)
    if image is None:
        image = ImageGrab.grab(bbox=(left, top, right, bottom))
    if len(sys.argv) >= 5:
        image = image.resize((int(sys.argv[3]), int(sys.argv[4])), 1)
    out = Path(output)
    out.parent.mkdir(parents=True, exist_ok=True)
    image.save(out)
    print(f"saved {out} {image.size} from hwnd={hwnd}")


if __name__ == "__main__":
    main()
