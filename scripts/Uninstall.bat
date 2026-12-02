@echo off
setlocal enabledelayedexpansion
title Final Fantasy IX - Archipelago Mod Uninstaller
echo ========================================================================
echo    Final Fantasy IX - Archipelago Multiworld Mod Uninstaller
echo ========================================================================
echo.

rem 0. Abort if FF9 is currently running (locked DLLs cannot be deleted or restored)
tasklist /FI "IMAGENAME eq FF9.exe" 2>nul | find /I "FF9.exe" >nul
if !ERRORLEVEL! equ 0 (
    echo [ERROR] Final Fantasy IX ^(FF9.exe^) is currently running!
    echo Please close the game completely and run this uninstaller again.
    echo.
    pause
    exit /b 1
)

set "SCRIPT_DIR=%~dp0"
set "GAME_DIR="

rem 1. Only use the local Final Fantasy IX directory (current folder or immediate parent)
if exist "%SCRIPT_DIR%FF9_Launcher.exe" (
    set "GAME_DIR=%SCRIPT_DIR%"
) else if exist "%SCRIPT_DIR%..\FF9_Launcher.exe" (
    pushd "%SCRIPT_DIR%.."
    set "GAME_DIR=!CD!\"
    popd
)

if "!GAME_DIR!"=="" (
    echo [ERROR] Could not find FF9_Launcher.exe in this folder.
    echo Please place Uninstall.bat directly inside your "FINAL FANTASY IX"
    echo folder ^(where FF9_Launcher.exe is located^) and run it from there.
    echo.
    pause
    exit /b 1
)

echo [INFO] Detected Final Fantasy IX at:
echo        "!GAME_DIR!"
echo.

set /a ERRORS=0

rem 4. Restore original assemblies from backups
echo [1/2] Restoring vanilla game assemblies from non-destructive backups...

set "MANAGED_DIR=!GAME_DIR!x64\FF9_Data\Managed\"

if exist "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" (
    call :RestoreBackup "!MANAGED_DIR!Assembly-CSharp.dll" "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" "Assembly-CSharp.dll"
) else if exist "!MANAGED_DIR!Assembly-CSharp.original.bak" (
    call :RestoreBackup "!MANAGED_DIR!Assembly-CSharp.dll" "!MANAGED_DIR!Assembly-CSharp.original.bak" "Assembly-CSharp.dll (legacy backup)"
) else (
    echo       [*] No Assembly-CSharp backup found - Assembly-CSharp was already clean.
)

if exist "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" (
    call :RestoreBackup "!MANAGED_DIR!Memoria.Prime.dll" "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" "Memoria.Prime.dll"
) else if exist "!MANAGED_DIR!Memoria.Prime.original.bak" (
    call :RestoreBackup "!MANAGED_DIR!Memoria.Prime.dll" "!MANAGED_DIR!Memoria.Prime.original.bak" "Memoria.Prime.dll (legacy backup)"
)

rem 5. Remove Archipelago mod-specific files (and verify every deletion actually succeeded)
echo.
echo [2/2] Removing Archipelago mod files...

call :DeleteFile "!GAME_DIR!x64\version.dll" "x64\version.dll"
call :DeleteFile "!GAME_DIR!x64\doorstop_config.ini" "x64\doorstop_config.ini"

call :DeleteFile "!MANAGED_DIR!Memoria.Archipelago.dll" "x64\FF9_Data\Managed\Memoria.Archipelago.dll"
call :DeleteFile "!MANAGED_DIR!Memoria.Archipelago.pdb" "x64\FF9_Data\Managed\Memoria.Archipelago.pdb"
call :DeleteFile "!MANAGED_DIR!Archipelago.MultiClient.Net.dll" "x64\FF9_Data\Managed\Archipelago.MultiClient.Net.dll"
call :DeleteFile "!MANAGED_DIR!websocket-sharp.dll" "x64\FF9_Data\Managed\websocket-sharp.dll"
call :DeleteGlob "!MANAGED_DIR!Mono.Cecil*.dll" "x64\FF9_Data\Managed\Mono.Cecil*.dll"

rem Also clean up 32-bit Managed folder if files were ever placed there
set "MANAGED_X86=!GAME_DIR!FF9_Data\Managed\"
call :DeleteFile "!MANAGED_X86!Memoria.Archipelago.dll" "FF9_Data\Managed\Memoria.Archipelago.dll"
call :DeleteFile "!MANAGED_X86!Memoria.Archipelago.pdb" "FF9_Data\Managed\Memoria.Archipelago.pdb"
call :DeleteFile "!MANAGED_X86!Archipelago.MultiClient.Net.dll" "FF9_Data\Managed\Archipelago.MultiClient.Net.dll"
call :DeleteFile "!MANAGED_X86!websocket-sharp.dll" "FF9_Data\Managed\websocket-sharp.dll"

call :DeleteDir "!GAME_DIR!x64\Patcher" "x64\Patcher\"
call :DeleteDir "!GAME_DIR!Archipelago" "Archipelago\"

echo.
if !ERRORS! gtr 0 (
    echo ========================================================================
    echo    [ERROR] Uninstall finished with !ERRORS! error^(s^).
    echo ========================================================================
    echo.
    echo Some mod files could not be removed ^(for example, due to file locks or
    echo Windows folder permissions under Program Files^).
    echo Close Final Fantasy IX and try right-clicking Uninstall.bat -^>
    echo "Run as administrator", or delete the listed files manually.
    echo.
    pause
    exit /b 1
)

echo ========================================================================
echo    [SUCCESS] Final Fantasy IX Restored to Vanilla Memoria
echo ========================================================================
echo.
echo The game is now completely unpatched and returned to its original state.
echo.
pause
exit /b 0

:RestoreBackup
if exist "%~2" (
    copy /Y "%~2" "%~1" >nul 2>&1
    if !ERRORLEVEL! neq 0 (
        echo       [ERROR] Failed to restore %~3 ^(close FF9 or Run as administrator^).
        set /a ERRORS+=1
    ) else (
        del /f /q "%~2" >nul 2>&1
        echo       [+] Restored %~3 from backup.
    )
)
exit /b 0

:DeleteFile
if exist "%~1" (
    del /f /q "%~1" >nul 2>&1
    if exist "%~1" (
        echo       [ERROR] Failed to remove %~2 ^(file locked or access denied^).
        set /a ERRORS+=1
    ) else (
        echo       [-] Removed %~2
    )
)
exit /b 0

:DeleteGlob
if exist "%~1" (
    del /f /q "%~1" >nul 2>&1
    if exist "%~1" (
        echo       [ERROR] Failed to remove %~2 ^(file locked or access denied^).
        set /a ERRORS+=1
    ) else (
        echo       [-] Removed %~2
    )
)
exit /b 0

:DeleteDir
if exist "%~1" (
    rd /s /q "%~1" >nul 2>&1
    if exist "%~1" (
        echo       [ERROR] Failed to remove %~2 ^(directory locked or access denied^).
        set /a ERRORS+=1
    ) else (
        echo       [-] Removed %~2
    )
)
exit /b 0
