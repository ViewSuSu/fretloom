"""Click a point inside the Fretloom window using screenshot-relative coordinates.

Usage: python scripts/click_window.py <title> <x> <y> <screenshot_width> <screenshot_height>
Coordinates are interpreted in the same space as the PNG written by capture_window.py.
"""

import ctypes
import sys
import time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    user32.SetProcessDPIAware()


def find_window(title_part: str) -> int:
    found = []

    def is_fretloom_process(hwnd) -> bool:
        pid = ctypes.c_ulong()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        handle = kernel32.OpenProcess(0x1000, False, pid.value)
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
    best, best_area = found[0], 0
    for candidate in found:
        rect = (ctypes.c_long * 4)()
        user32.GetWindowRect(candidate, ctypes.byref(rect))
        area = max(0, rect[2] - rect[0]) * max(0, rect[3] - rect[1])
        if area > best_area:
            best, best_area = candidate, area
    return best


def main():
    if len(sys.argv) < 6:
        raise SystemExit(__doc__)
    title, x, y, sw, sh = sys.argv[1], float(sys.argv[2]), float(sys.argv[3]), float(sys.argv[4]), float(sys.argv[5])
    hwnd = find_window(title)
    if not hwnd:
        raise SystemExit(f"window not found: {title}")
    user32.ShowWindow(hwnd, 9)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.35)
    rect = (ctypes.c_long * 4)()
    user32.GetWindowRect(hwnd, ctypes.byref(rect))
    left, top, right, bottom = rect
    px = int(left + (right - left) * x / sw)
    py = int(top + (bottom - top) * y / sh)
    user32.SetCursorPos(px, py)
    time.sleep(0.1)
    user32.mouse_event(0x0002, 0, 0, 0, 0)
    # Hold the button briefly: custom controls read IsLeftButtonPressed on
    # PointerPressed, and an instantaneous down+up can be coalesced to a release.
    time.sleep(0.09)
    user32.mouse_event(0x0004, 0, 0, 0, 0)
    print(f"clicked ({px}, {py}) from ({x}, {y}) in {sw}x{sh}")


if __name__ == "__main__":
    main()
