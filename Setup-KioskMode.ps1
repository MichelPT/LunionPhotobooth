# Lunion Photobooth - Kiosk Mode Setup Script
# Run as Administrator for full functionality

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Lunion Photobooth - Kiosk Mode Setup" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Check if running as administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "❌ This script requires Administrator privileges!" -ForegroundColor Red
    Write-Host "   Right-click and select 'Run as Administrator'" -ForegroundColor Yellow
    Write-Host ""
    pause
    exit 1
}

Write-Host "✅ Running with Administrator privileges" -ForegroundColor Green
Write-Host ""

# Menu
Write-Host "Select an option:" -ForegroundColor Yellow
Write-Host "1. Enable Kiosk Mode (Disable edge gestures)" -ForegroundColor White
Write-Host "2. Disable Kiosk Mode (Re-enable edge gestures)" -ForegroundColor White
Write-Host "3. Configure Auto-Start on Boot" -ForegroundColor White
Write-Host "4. Remove Auto-Start" -ForegroundColor White
Write-Host "5. Full Kiosk Setup (Recommended)" -ForegroundColor Green
Write-Host "6. Exit" -ForegroundColor White
Write-Host ""

$choice = Read-Host "Enter your choice (1-6)"

function Enable-KioskMode {
 Write-Host "`n🔒 Enabling Kiosk Mode..." -ForegroundColor Cyan

    # Disable edge gestures
  $edgeUIPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\ImmersiveShell\EdgeUI"
    New-Item -Path $edgeUIPath -Force | Out-Null
    Set-ItemProperty -Path $edgeUIPath -Name "DisableTLCorner" -Value 1 -Type DWord
    Set-ItemProperty -Path $edgeUIPath -Name "DisableTRCorner" -Value 1 -Type DWord
    Set-ItemProperty -Path $edgeUIPath -Name "DisableCharmsHint" -Value 1 -Type DWord
    Set-ItemProperty -Path $edgeUIPath -Name "DisableBRCorner" -Value 1 -Type DWord
    Write-Host "✅ Edge gestures disabled" -ForegroundColor Green
    
    # Disable Task Manager (Ctrl+Alt+Del)
    $policiesPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\System"
    New-Item -Path $policiesPath -Force | Out-Null
    Set-ItemProperty -Path $policiesPath -Name "DisableTaskMgr" -Value 1 -Type DWord
    Write-Host "✅ Task Manager disabled" -ForegroundColor Green
    
    # Disable tablet mode gestures
    $touchpadPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad"
    New-Item -Path $touchpadPath -Force | Out-Null
    Set-ItemProperty -Path $touchpadPath -Name "AAPThreshold" -Value 0 -Type DWord
    Set-ItemProperty -Path $touchpadPath -Name "Enabled" -Value 0 -Type DWord
    Write-Host "✅ Tablet gestures disabled" -ForegroundColor Green
    
    Write-Host "`n✅ Kiosk Mode enabled successfully!" -ForegroundColor Green
    Write-Host "   Touch edge gestures are now blocked." -ForegroundColor White
    Write-Host "   Use Alt+F4 to close the application." -ForegroundColor Yellow
}

function Disable-KioskMode {
  Write-Host "`n🔓 Disabling Kiosk Mode..." -ForegroundColor Cyan
    
    # Re-enable edge gestures
    $edgeUIPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\ImmersiveShell\EdgeUI"
    if (Test-Path $edgeUIPath) {
      Remove-ItemProperty -Path $edgeUIPath -Name "DisableTLCorner" -ErrorAction SilentlyContinue
   Remove-ItemProperty -Path $edgeUIPath -Name "DisableTRCorner" -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path $edgeUIPath -Name "DisableCharmsHint" -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path $edgeUIPath -Name "DisableBRCorner" -ErrorAction SilentlyContinue
   Write-Host "✅ Edge gestures re-enabled" -ForegroundColor Green
    }
    
    # Re-enable Task Manager
    $policiesPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\System"
    if (Test-Path $policiesPath) {
        Remove-ItemProperty -Path $policiesPath -Name "DisableTaskMgr" -ErrorAction SilentlyContinue
        Write-Host "✅ Task Manager re-enabled" -ForegroundColor Green
    }
    
    # Re-enable tablet gestures
    $touchpadPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad"
    if (Test-Path $touchpadPath) {
        Remove-ItemProperty -Path $touchpadPath -Name "AAPThreshold" -ErrorAction SilentlyContinue
 Remove-ItemProperty -Path $touchpadPath -Name "Enabled" -ErrorAction SilentlyContinue
        Write-Host "✅ Tablet gestures re-enabled" -ForegroundColor Green
    }
    
    Write-Host "`n✅ Kiosk Mode disabled successfully!" -ForegroundColor Green
}

function Enable-AutoStart {
    Write-Host "`n🚀 Configuring Auto-Start..." -ForegroundColor Cyan
    
$appPath = Read-Host "Enter the full path to LunionPhotobooth.exe"
  
    if (-not (Test-Path $appPath)) {
        Write-Host "❌ File not found: $appPath" -ForegroundColor Red
    return
    }
  
    # Add to startup folder
    $startupFolder = [Environment]::GetFolderPath('Startup')
    $shortcutPath = Join-Path $startupFolder "LunionPhotobooth.lnk"
    
    $WshShell = New-Object -ComObject WScript.Shell
    $shortcut = $WshShell.CreateShortcut($shortcutPath)
  $shortcut.TargetPath = $appPath
    $shortcut.WorkingDirectory = Split-Path $appPath
    $shortcut.Save()
    
    Write-Host "✅ Auto-start configured" -ForegroundColor Green
    Write-Host " Application will start on Windows boot" -ForegroundColor White
}

function Disable-AutoStart {
    Write-Host "`n🛑 Removing Auto-Start..." -ForegroundColor Cyan
    
 $startupFolder = [Environment]::GetFolderPath('Startup')
    $shortcutPath = Join-Path $startupFolder "LunionPhotobooth.lnk"
    
    if (Test-Path $shortcutPath) {
        Remove-Item $shortcutPath -Force
        Write-Host "✅ Auto-start removed" -ForegroundColor Green
    } else {
        Write-Host "⚠️  Auto-start was not configured" -ForegroundColor Yellow
    }
}

function Full-KioskSetup {
    Write-Host "`n🎯 Full Kiosk Setup" -ForegroundColor Cyan
    Write-Host "   This will configure:" -ForegroundColor White
    Write-Host "   - Disable edge gestures" -ForegroundColor White
    Write-Host "   - Hide taskbar" -ForegroundColor White
    Write-Host "   - Disable sleep mode" -ForegroundColor White
    Write-Host "   - Configure auto-start (optional)" -ForegroundColor White
    Write-Host ""
    
    $confirm = Read-Host "Continue? (Y/N)"
    if ($confirm -ne 'Y' -and $confirm -ne 'y') {
    Write-Host "Cancelled." -ForegroundColor Yellow
        return
    }
    
    # Enable kiosk mode
    Enable-KioskMode
    
    # Disable sleep and screensaver
    Write-Host "`n⚡ Configuring power settings..." -ForegroundColor Cyan
    powercfg /change monitor-timeout-ac 0
    powercfg /change monitor-timeout-dc 0
    powercfg /change standby-timeout-ac 0
    powercfg /change standby-timeout-dc 0
    Write-Host "✅ Sleep mode disabled" -ForegroundColor Green
    
    # Auto-hide taskbar
    Write-Host "`n📊 Configuring taskbar..." -ForegroundColor Cyan
    $taskbarPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3"
    if (Test-Path $taskbarPath) {
        # Note: Taskbar auto-hide requires user to do it manually or use additional tools
        Write-Host "⚠️  Please manually set taskbar to auto-hide:" -ForegroundColor Yellow
   Write-Host "Right-click taskbar → Taskbar settings → Auto-hide" -ForegroundColor White
    }
    
    # Ask about auto-start
    Write-Host ""
    $autoStart = Read-Host "Configure auto-start on boot? (Y/N)"
    if ($autoStart -eq 'Y' -or $autoStart -eq 'y') {
 Enable-AutoStart
    }
    
    Write-Host "`n✅ Full kiosk setup completed!" -ForegroundColor Green
    Write-Host "   Restart the PC for all changes to take effect." -ForegroundColor Yellow
}

# Execute choice
switch ($choice) {
    "1" { Enable-KioskMode }
    "2" { Disable-KioskMode }
    "3" { Enable-AutoStart }
    "4" { Disable-AutoStart }
    "5" { Full-KioskSetup }
    "6" { 
      Write-Host "Exiting..." -ForegroundColor White
        exit 0
    }
    default {
        Write-Host "❌ Invalid choice!" -ForegroundColor Red
    }
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
pause
