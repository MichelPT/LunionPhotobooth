@echo off
echo ========================================
echo   Lunion Photobooth - Publishing Script
echo ========================================
echo.

REM Clean previous builds
echo [1/5] Cleaning previous builds...
rmdir /s /q "bin\Release" 2>nul
rmdir /s /q "obj\Release" 2>nul
rmdir /s /q "Deploy" 2>nul
echo Done.
echo.

REM Restore dependencies
echo [2/5] Restoring dependencies...
dotnet restore
if %errorlevel% neq 0 (
    echo ERROR: Restore failed!
    pause
    exit /b %errorlevel%
)
echo Done.
echo.

REM Build the project
echo [3/5] Building project (Release)...
dotnet build -c Release
if %errorlevel% neq 0 (
    echo ERROR: Build failed!
    pause
exit /b %errorlevel%
)
echo Done.
echo.

REM Publish self-contained application
echo [4/5] Publishing self-contained application...
dotnet publish -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:PublishReadyToRun=true ^
    -p:TieredCompilation=false ^
    --output "Deploy\LunionPhotobooth"

if %errorlevel% neq 0 (
    echo ERROR: Publish failed!
    pause
    exit /b %errorlevel%
)
echo Done.
echo.

REM Copy additional files
echo [5/5] Copying additional files...

REM Copy Assets folder if not included
if exist "Assets" (
    xcopy "Assets" "Deploy\LunionPhotobooth\Assets\" /E /I /Y /EXCLUDE:exclude-assets.txt 2>nul
    if exist "Deploy\LunionPhotobooth\Assets\" (
        echo Assets folder copied.
  )
)

REM Create README for users
echo Creating deployment README...
(
echo ========================================
echo   Lunion Photobooth - Installation
echo ========================================
echo.
echo SYSTEM REQUIREMENTS:
echo - Windows 10/11 (64-bit^)
echo - Webcam or USB camera
echo - Minimum 4GB RAM
echo - 1GB free disk space
echo.
echo INSTALLATION:
echo 1. Copy the entire "LunionPhotobooth" folder to your computer
echo 2. Double-click "LunionPhotobooth.exe" to run
echo 3. No installation required!
echo.
echo FIRST RUN:
echo - The app will download frame templates on first launch
echo - Make sure you have an internet connection
echo - Camera permissions will be requested
echo.
echo CONFIGURATION:
echo - Edit appsettings.json to configure:
echo   * Supabase credentials
echo   * Midtrans payment settings
echo   * Backend API URL
echo   * Camera settings
echo.
echo TROUBLESHOOTING:
echo - If camera doesn't work: Check Windows camera privacy settings
echo - If app doesn't start: Install Visual C++ Redistributable 2015-2022
echo   Download: https://aka.ms/vs/17/release/vc_redist.x64.exe
echo - For errors: Check the console output for details
echo.
echo KIOSK MODE:
echo - Touch gestures are automatically blocked when app starts
echo - Use Alt+F4 to exit the application
echo - Run Setup-KioskMode.ps1 as Administrator for advanced setup
echo.
echo SUPPORT:
echo GitHub: https://github.com/MichelPT/LunionPhotobooth
) > "Deploy\LunionPhotobooth\README.txt"

echo README.txt created.

REM Copy configuration template
if exist "appsettings.template.json" (
    copy "appsettings.template.json" "Deploy\LunionPhotobooth\appsettings.template.json" >nul
    echo Configuration template copied.
)

REM Copy kiosk mode script
if exist "Setup-KioskMode.ps1" (
    copy "Setup-KioskMode.ps1" "Deploy\LunionPhotobooth\Setup-KioskMode.ps1" >nul
    echo Kiosk mode script copied.
)

REM Copy documentation
if exist "KIOSK_MODE.md" (
    copy "KIOSK_MODE.md" "Deploy\LunionPhotobooth\KIOSK_MODE.md" >nul
    echo Kiosk mode documentation copied.
)

REM Create a run script
echo Creating run script...
(
echo @echo off
echo title Lunion Photobooth
echo echo Starting Lunion Photobooth...
echo echo.
echo start "" "LunionPhotobooth.exe"
) > "Deploy\LunionPhotobooth\Run Photobooth.bat"

echo Run script created.
echo.

REM Create ZIP archive (optional - requires PowerShell)
echo Creating ZIP archive...
powershell -Command "Compress-Archive -Path 'Deploy\LunionPhotobooth\*' -DestinationPath 'Deploy\LunionPhotobooth-v1.0.0.zip' -Force" 2>nul
if %errorlevel% equ 0 (
    echo ZIP archive created: Deploy\LunionPhotobooth-v1.0.0.zip
) else (
    echo Note: Could not create ZIP archive (PowerShell required^)
)
echo.

echo ========================================
echo   DEPLOYMENT PACKAGE READY!
echo ========================================
echo.
echo Location: Deploy\LunionPhotobooth\
echo Main executable: LunionPhotobooth.exe
echo ZIP archive: Deploy\LunionPhotobooth-v1.0.0.zip
echo.
echo NEXT STEPS:
echo 1. Test the application in Deploy\LunionPhotobooth\
echo 2. Edit appsettings.json with your credentials
echo 3. Copy the entire folder to target PC
echo 4. Install Visual C++ Redistributable on target PC
echo 5. Create a desktop shortcut to LunionPhotobooth.exe
echo.
echo IMPORTANT:
echo - Do NOT commit appsettings.json with real credentials to Git
echo - Use appsettings.template.json as reference
echo - Configure each deployment separately
echo.
echo Press any key to open deployment folder...
pause > nul
explorer "Deploy\LunionPhotobooth"
