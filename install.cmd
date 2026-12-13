@echo off
rem Builds ThemeToggle.exe with the C# compiler that ships with Windows, installs it, adds a Start menu shortcut,
rem sets it to start at login on first install and runs it. Double-click it, or run it from a command prompt.
setlocal
set "dir=%LOCALAPPDATA%\ThemeToggle"
set "exe=%LOCALAPPDATA%\ThemeToggle\ThemeToggle.exe"
set "new=%LOCALAPPDATA%\ThemeToggle\ThemeToggle.new.exe"
set "lnk=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Theme Toggle.lnk"
if not exist "%dir%" mkdir "%dir%"

rem Compiled to a side file first, so a compile error leaves the running copy alone.
set "framework=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
"%framework%\csc.exe" /nologo /target:winexe /optimize "/win32icon:%~dp0ThemeToggle.ico" "/lib:%framework%\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll "/out:%new%" "%~dp0ThemeToggle.cs" || goto :fail
rem Checks the sunrise maths against known times before the running copy is touched.
"%new%" --selftest || (echo Self-test failed.& goto :fail)
rem Asks the running copy to close, so it removes its tray icon (a killed one leaves a dead icon until hovered).
rem Stops only the installed copy if it is still running 5 seconds later, such as a build from before the signal existed.
powershell -NoProfile -Command "$s = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('ThemeToggle.Exit', [ref]$s)) { [void]$s.Set() }; Get-Process ThemeToggle -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($env:dir + '\', 'OrdinalIgnoreCase') } | ForEach-Object { if (-not $_.WaitForExit(5000)) { $_.Kill(); [void]$_.WaitForExit(5000) } }"
rem Gives Windows a moment to release the closed exe; ping, because timeout fails when input is redirected.
ping -n 2 127.0.0.1 >nul
rem Start at login only on first install, so a rebuild keeps the tray menu's "Start at login" choice.
set "first="
if not exist "%exe%" set "first=1"
move /y "%new%" "%exe%" >nul || goto :fail
rem Paths reach PowerShell through the environment, so a quote or & in the user name cannot break the command.
powershell -NoProfile -Command "if ($env:first) { Set-ItemProperty HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run ThemeToggle ([char]34 + $env:exe + [char]34) }; $s = (New-Object -ComObject WScript.Shell).CreateShortcut($env:lnk); $s.TargetPath = $env:exe; $s.Save()" || goto :fail
rem Launched by Explorer so it does not hold this script's console open.
explorer "%exe%"
echo Installed and started "%exe%"
exit /b 0

:fail
echo Install failed, see the message above.
rem Keeps a double-clicked window open long enough to read the error.
pause
exit /b 1
