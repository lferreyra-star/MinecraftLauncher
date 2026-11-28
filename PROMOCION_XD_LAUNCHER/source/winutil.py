import ctypes
from ctypes import wintypes

u32 = ctypes.windll.user32
WNDENUMPROC = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
WM_LBUTTONDOWN, WM_LBUTTONUP = 0x0201, 0x0202

def find_window_by_pid(pid, title_contains=None):
    found = []
    def cb(hwnd, _):
        p = wintypes.DWORD()
        u32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and u32.IsWindowVisible(hwnd):
            n = u32.GetWindowTextLengthW(hwnd)
            if n:
                buf = ctypes.create_unicode_buffer(n + 1)
                u32.GetWindowTextW(hwnd, buf, n + 1)
                title = buf.value
                if not title_contains or title_contains.lower() in title.lower():
                    found.append((hwnd, title))
        return True
    u32.EnumWindows(WNDENUMPROC(cb), 0)
    return found

def get_rect(hwnd):
    r = wintypes.RECT()
    u32.GetWindowRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom

def get_client_rect(hwnd):
    r = wintypes.RECT()
    u32.GetClientRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom

def click_client(hwnd, x, y):
    lp = (y << 16) | (x & 0xffff)
    u32.PostMessageW(hwnd, WM_LBUTTONDOWN, 1, lp)
    ctypes.windll.kernel32.Sleep(80)
    u32.PostMessageW(hwnd, WM_LBUTTONUP, 0, lp)

def click_abs(x, y):
    u32.SetCursorPos(int(x), int(y))
    u32.mouse_event(0x0002, 0, 0, 0, 0)
    ctypes.windll.kernel32.Sleep(90)
    u32.mouse_event(0x0004, 0, 0, 0, 0)
    u32.SetCursorPos(0, 0)


def activate(hwnd):
    u32.ShowWindow(hwnd, 9)
    u32.SetForegroundWindow(hwnd)
