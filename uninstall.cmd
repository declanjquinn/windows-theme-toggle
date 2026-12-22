@echo off
rem Stops Theme Toggle and removes what install.cmd and the tray menu added: the program folder, the Start menu
rem shortcut, the start-at-login entry and the app's settings. The current light or dark mode is left as it is.
setlocal
set "dir=%LOCALAPPDATA%\ThemeToggle"
set "lnk=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Theme Toggle.lnk"

rem Paths reach PowerShell through the environment, so a quote or & in the user name cannot break the command.
rem Asks the running copy to close, so it removes its tray icon (a killed one leaves a dead icon until hovered), and
rem waits for it to exit so its exe can be deleted. If it is still running 5 seconds later it is stopped: only the
rem installed copy, not another program that happens to be called ThemeToggle.exe.
powershell -NoProfile -Command "$ErrorActionPreference = 'Stop'; $s = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('ThemeToggle.Exit', [ref]$s)) { [void]$s.Set() }; Get-Process ThemeToggle -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($env:dir + '\', 'OrdinalIgnoreCase') } | ForEach-Object { if (-not $_.WaitForExit(5000)) { $_.Kill(); [void]$_.WaitForExit(5000) } }; $run = 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'; if ((Get-ItemProperty $run).ThemeToggle) { Remove-ItemProperty $run ThemeToggle }; $approved = 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'; if ((Get-ItemProperty $approved -ErrorAction SilentlyContinue).ThemeToggle) { Remove-ItemProperty $approved ThemeToggle }; if (Test-Path HKCU:\SOFTWARE\ThemeToggle) { Remove-Item HKCU:\SOFTWARE\ThemeToggle -Recurse }" || goto :fail
if exist "%lnk%" del "%lnk%"
if exist "%dir%" rmdir /s /q "%dir%"
rem rmdir does not report failure in its exit code, so check the folder is gone.
if exist "%dir%" (echo Could not delete "%dir%".& goto :fail)
echo Theme Toggle is uninstalled.
exit /b 0

:fail
echo Uninstall failed, see the message above.
rem Keeps a double-clicked window open long enough to read the error.
pause
exit /b 1
