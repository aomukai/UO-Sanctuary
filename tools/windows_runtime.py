"""The Windows equivalents of the launcher's process and window checks."""

from contextlib import contextmanager
import ctypes
from ctypes import wintypes
from typing import NamedTuple

from .launcher_config import read_json


class Process(NamedTuple):
    handle: int
    started_ns: int


@contextmanager
def open_process(pid):
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.OpenProcess.argtypes = (wintypes.DWORD, wintypes.BOOL, wintypes.DWORD)
    kernel.OpenProcess.restype = wintypes.HANDLE
    kernel.CloseHandle.argtypes = (wintypes.HANDLE,)
    kernel.GetProcessTimes.argtypes = (wintypes.HANDLE,) + (ctypes.POINTER(wintypes.FILETIME),) * 4
    handle = kernel.OpenProcess(0x00101000, False, pid)  # SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION
    if not handle:
        yield None
        return
    try:
        created, exited, kernel_time, user_time = (wintypes.FILETIME() for _ in range(4))
        if not kernel.GetProcessTimes(handle, *(ctypes.byref(item) for item in (created, exited, kernel_time, user_time))):
            yield None
            return
        ticks = (created.dwHighDateTime << 32) | created.dwLowDateTime
        yield Process(handle, (ticks - 116444736000000000) * 100)
    finally:
        kernel.CloseHandle(handle)


def wait_for_exit(process, timeout_ms):
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.WaitForSingleObject.argtypes = (wintypes.HANDLE, wintypes.DWORD)
    kernel.WaitForSingleObject.restype = wintypes.DWORD
    return kernel.WaitForSingleObject(process.handle, timeout_ms) == 0


def process_from_file(path):
    try:
        settings = read_json(path)
        pid = settings.get("pid")
        if type(pid) is not int or not 0 < pid <= 0xFFFFFFFF:
            return None
        written = path.stat().st_mtime_ns
    except (OSError, ValueError):
        return None
    with open_process(pid) as process:
        if process and process.started_ns <= written and not wait_for_exit(process, 0):
            return settings
    return None


def close_game_window(pid):
    user = ctypes.WinDLL("user32", use_last_error=True)
    callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    user.EnumWindows.argtypes = (callback_type, wintypes.LPARAM)
    user.GetWindowThreadProcessId.argtypes = (wintypes.HWND, ctypes.POINTER(wintypes.DWORD))
    user.IsWindowVisible.argtypes = (wintypes.HWND,)
    user.PostMessageW.argtypes = (wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM)
    closed = False

    @callback_type
    def visit(hwnd, _):
        nonlocal closed
        owner = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and user.IsWindowVisible(hwnd):
            closed = bool(user.PostMessageW(hwnd, 0x0010, 0, 0)) or closed  # WM_CLOSE
        return True

    user.EnumWindows(visit, 0)
    return closed
