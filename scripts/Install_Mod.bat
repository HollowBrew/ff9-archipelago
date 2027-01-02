@echo off
setlocal enabledelayedexpansion
title Final Fantasy IX - Archipelago Mod Installer
echo ========================================================================
echo    Final Fantasy IX - Archipelago Multiworld Mod Installer
echo ========================================================================
echo.

rem 0. Abort if FF9 is currently running (locked DLLs cannot be copied or patched)
tasklist /FI "IMAGENAME eq FF9.exe" 2>nul | find /I "FF9.exe" >nul
if !ERRORLEVEL! equ 0 (
    echo [ERROR] Final Fantasy IX ^(FF9.exe^) is currently running!
    echo Please close the game completely and run this installer again.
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
    echo Please extract/place the mod files directly inside your "FINAL FANTASY IX"
    echo folder ^(where FF9_Launcher.exe is located^) and run Install_Mod.bat from there.
    echo.
    pause
    exit /b 1
)

echo [INFO] Target Final Fantasy IX directory:
echo        "!GAME_DIR!"
echo.

rem 2. Check for Memoria Mod prerequisite
if not exist "!GAME_DIR!Memoria.ini" (
    if not exist "!GAME_DIR!x64\FF9_Data\Managed\Memoria.Prime.dll" (
        echo ------------------------------------------------------------------------
        echo [PREREQUISITE WARNING] Memoria Mod is not installed!
        echo This Archipelago randomizer requires the Memoria Mod engine.
        echo.
        echo Please download and run Memoria.Patcher.exe once first:
        echo https://github.com/Albeoris/Memoria/releases
        echo ------------------------------------------------------------------------
        echo.
        start https://github.com/Albeoris/Memoria/releases
        pause
        exit /b 1
    )
)

rem 3. Copy Mod Files into Game Directory (skip self-copy if already extracted into game root)
echo [1/2] Preparing Archipelago mod files in game directory...

if not exist "!GAME_DIR!x64" mkdir "!GAME_DIR!x64" 2>nul
if not exist "!GAME_DIR!x64\Patcher" mkdir "!GAME_DIR!x64\Patcher" 2>nul
if not exist "!GAME_DIR!x64\FF9_Data\Managed" mkdir "!GAME_DIR!x64\FF9_Data\Managed" 2>nul

set /a COPY_ERRORS=0

if /I not "%SCRIPT_DIR%"=="!GAME_DIR!" (
    rem Clean up legacy Doorstop proxy files from older versions if present
    if exist "!GAME_DIR!x64\version.dll" del /f /q "!GAME_DIR!x64\version.dll" >nul 2>&1
    if exist "!GAME_DIR!x64\doorstop_config.ini" del /f /q "!GAME_DIR!x64\doorstop_config.ini" >nul 2>&1

    rem Copy Patcher files
    if exist "%SCRIPT_DIR%x64\Patcher" (
        xcopy /E /I /Y "%SCRIPT_DIR%x64\Patcher" "!GAME_DIR!x64\Patcher" >nul
        if !ERRORLEVEL! neq 0 set /a COPY_ERRORS+=1
    )

    rem Copy Managed assemblies
    if exist "%SCRIPT_DIR%x64\FF9_Data\Managed" (
        xcopy /E /I /Y "%SCRIPT_DIR%x64\FF9_Data\Managed" "!GAME_DIR!x64\FF9_Data\Managed" >nul
        if !ERRORLEVEL! neq 0 set /a COPY_ERRORS+=1
    )

    rem Register in Memoria Mod Manager (Archipelago directory)
    if exist "%SCRIPT_DIR%Archipelago" (
        xcopy /E /I /Y "%SCRIPT_DIR%Archipelago" "!GAME_DIR!Archipelago" >nul
        if !ERRORLEVEL! neq 0 set /a COPY_ERRORS+=1
        echo       Registered Archipelago with Memoria Mod Directory.
    )

    rem Copy default archipelago.ini if not already existing
    if not exist "!GAME_DIR!archipelago.ini" (
        if exist "%SCRIPT_DIR%archipelago.ini" (
            copy /Y "%SCRIPT_DIR%archipelago.ini" "!GAME_DIR!archipelago.ini" >nul
            if !ERRORLEVEL! neq 0 set /a COPY_ERRORS+=1
        )
    )

    if !COPY_ERRORS! gtr 0 (
        echo [ERROR] One or more files failed to copy ^(check folder permissions or Run as administrator^).
        echo.
        pause
        exit /b 1
    )
    echo       Files copied successfully.
) else (
    echo       Running directly from game root - verifying mod files are in place.
)

rem 4. Backup (or restore clean backup on update) and Patch Assembly-CSharp & Memoria.Prime
echo.
echo [2/2] Preparing clean assemblies and injecting Archipelago game hooks...

set "MANAGED_DIR=!GAME_DIR!x64\FF9_Data\Managed\"

if not exist "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" (
    if exist "!MANAGED_DIR!Assembly-CSharp.original.bak" (
        copy /Y "!MANAGED_DIR!Assembly-CSharp.original.bak" "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" >nul
        echo       Adopted existing backup: Assembly-CSharp.dll.archipelago_backup
    ) else if exist "!MANAGED_DIR!Assembly-CSharp.dll" (
        copy /Y "!MANAGED_DIR!Assembly-CSharp.dll" "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" >nul
        echo       Created non-destructive backup: Assembly-CSharp.dll.archipelago_backup
    )
) else (
    copy /Y "!MANAGED_DIR!Assembly-CSharp.dll.archipelago_backup" "!MANAGED_DIR!Assembly-CSharp.dll" >nul
    echo       Restored clean Assembly-CSharp.dll from backup before re-patching.
)

if not exist "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" (
    if exist "!MANAGED_DIR!Memoria.Prime.original.bak" (
        copy /Y "!MANAGED_DIR!Memoria.Prime.original.bak" "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" >nul
        echo       Adopted existing backup: Memoria.Prime.dll.archipelago_backup
    ) else if exist "!MANAGED_DIR!Memoria.Prime.dll" (
        copy /Y "!MANAGED_DIR!Memoria.Prime.dll" "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" >nul
        echo       Created non-destructive backup: Memoria.Prime.dll.archipelago_backup
    )
) else (
    copy /Y "!MANAGED_DIR!Memoria.Prime.dll.archipelago_backup" "!MANAGED_DIR!Memoria.Prime.dll" >nul
    echo       Restored clean Memoria.Prime.dll from backup before re-patching.
)

if exist "!GAME_DIR!x64\Patcher\Patcher.exe" (
    "!GAME_DIR!x64\Patcher\Patcher.exe" --patch "!GAME_DIR!"
    if !ERRORLEVEL! neq 0 (
        echo [ERROR] Patcher failed to inject Archipelago hooks.
        echo Make sure Final Fantasy IX is closed and try right-clicking Install_Mod.bat
        echo -^> "Run as administrator" if installed under Program Files.
        echo.
        pause
        exit /b 1
    )
) else (
    echo [ERROR] Patcher.exe not found at "!GAME_DIR!x64\Patcher\Patcher.exe".
    echo Please re-extract the full mod zip and run Install_Mod.bat again.
    echo.
    pause
    exit /b 1
)

echo.
echo ========================================================================
echo    [SUCCESS] Final Fantasy IX Archipelago Mod is Ready to Play!
echo ========================================================================
echo.
echo 1. Make sure ff9.apworld is installed in your Archipelago "custom_worlds" folder.
echo 2. Open ArchipelagoLauncher.exe and click "Final Fantasy IX Client".
echo 3. Connect to your server with your slot name ^(e.g. Zidane^).
echo 4. Launch Final Fantasy IX from Steam and click "New Game"!
echo.
pause
