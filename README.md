# 🎉 Lunion Photobooth Application

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)](https://dotnet.microsoft.com/)
[![Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6)](https://www.microsoft.com/windows)
[![License](https://img.shields.io/badge/License-Private-red)](LICENSE)

Professional photobooth application with touchscreen support, kiosk mode, frame templates, filters, payment integration, and QR code generation.

---

## 📋 Table of Contents

- [Features](#-features)
- [System Requirements](#-system-requirements)
- [Quick Start](#-quick-start)
- [Deployment](#-deployment)
- [Maintenance](#-maintenance)
- [Configuration](#-configuration)
- [Troubleshooting](#-troubleshooting)
- [Development](#-development)

---

## ✨ Features

### Core Features
- 📸 **Live Camera Feed** - Real-time preview with OpenCV
- 🖼️ **Frame Templates** - Multiple frame designs with shape masking (circle, polygon, etc.)
- 🎨 **Photo Filters** - Grayscale, sepia, vintage effects
- 🔄 **Photo Retake** - Easy retake of individual photos
- 🎬 **Video Export** - MP4 slideshow generation (H.264)
- 🖨️ **Print Support** - High-quality photo printing

### Payment & Vouchers
- 💳 **Midtrans Integration** - QRIS payment support
- 🎫 **Voucher System** - Discount codes with Supabase validation
- 💰 **Dynamic Pricing** - Base + additional print pricing
- 📊 **Real-time Price Display** - Shows discounts and final price

### User Experience
- 👆 **Touch Screen Optimized** - Full touch UI support
- 🔒 **Kiosk Mode** - Prevents exit via touch gestures (Alt+F4 only)
- ⏱️ **Session Management** - Automatic timeout and cleanup
- 📥 **QR Code Download** - Users can download photos via QR
- 📧 **Email Delivery** - Send photos to users' email

### Technical
- 🚀 **Parallel Camera Init** - Fast startup with background loading
- 💾 **Export Management** - Organized photo folders with timestamps
- 🎯 **Error Handling** - Graceful error recovery
- 📝 **Logging** - Comprehensive console logging

---

## 💻 System Requirements

### Minimum Requirements
- **OS**: Windows 10 (64-bit, version 1809 or later) or Windows 11
- **CPU**: Intel Core i3 or AMD equivalent (2.0 GHz+)
- **RAM**: 4GB
- **Storage**: 5GB free space (2GB app + 3GB for photos)
- **Camera**: USB webcam or integrated camera (720p minimum)
- **Display**: 1920x1080 (Full HD)
- **Network**: Internet connection for frame downloads and payments

### Recommended for Production
- **OS**: Windows 10 Pro/11 Pro (64-bit)
- **CPU**: Intel Core i5 or AMD Ryzen 5 (3.0 GHz+)
- **RAM**: 8GB
- **Storage**: 10GB+ free space (SSD recommended)
- **Camera**: 1080p USB camera with good lighting
- **Display**: 1920x1080 touchscreen (capacitive)
- **Network**: Stable internet (10 Mbps+)

### Software Dependencies
- ✅ **.NET 8 Desktop Runtime** (included in self-contained build)
- ✅ **Visual C++ Redistributable 2015-2022** (for OpenCV)
  - Download: https://aka.ms/vs/17/release/vc_redist.x64.exe

---

## 🚀 Quick Start

### For End Users (Production)

1. **Download the latest release**
   ```
   Go to: Releases section (GitHub private repo)
   Download: LunionPhotobooth-vX.X.X.zip
   ```

2. **Extract and run**
   ```
   1. Extract ZIP to C:\PhotoboothApp\
   2. Double-click LunionPhotobooth.exe
   3. Follow on-screen setup
   ```

3. **Configure settings**
   ```
   Edit appsettings.json with your credentials
   ```

4. **Start photobooth**
   ```
   Run LunionPhotobooth.exe
   ```

---

## 📦 Deployment

### Method 1: Self-Contained Portable (Recommended) ⭐

**Best for:** Quick deployment, USB drives, multiple PCs

#### Build Deployment Package

```batch
# Clone repository
git clone https://github.com/MichelPT/LunionPhotobooth.git
cd LunionPhotobooth

# Option A: Use the publish script
publish-photobooth.bat

# Option B: Manual publish
dotnet publish -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:PublishReadyToRun=true ^
    --output Deploy\LunionPhotobooth
```

#### Deployment Package Contents

```
Deploy\LunionPhotobooth\
├── LunionPhotobooth.exe      ← Main application (self-contained)
├── appsettings.json   ← Configuration file
├── README.txt           ← User guide
├── Run Photobooth.bat   ← Quick launcher
├── Assets\← Application resources
│   ├── Frames\     ← Downloaded frame templates
│   ├── Fonts\    ← Custom fonts
│   └── [UI Images]           ← Buttons, backgrounds, etc.
└── [DLL files]    ← Required libraries
```

#### Deploy to Target PC

**Step 1: Copy files**
```
1. Copy entire Deploy\LunionPhotobooth\ folder to target PC
2. Recommended location: C:\PhotoboothApp\
```

**Step 2: Install Visual C++ Redistributable**
```
Download and install:
https://aka.ms/vs/17/release/vc_redist.x64.exe
```

**Step 3: Configure application**
```
Edit C:\PhotoboothApp\appsettings.json:
- Supabase credentials
- Midtrans API keys
- Backend API URL
```

**Step 4: Test run**
```
1. Double-click LunionPhotobooth.exe
2. Test camera, frames, payment
3. Create desktop shortcut for easy access
```

---

### Method 2: MSI Installer (Professional)

**Best for:** Professional installations, enterprise deployment

#### Create MSI Installer

1. **Install Visual Studio Extension**
   ```
   Extensions → Manage Extensions
   Search: "Microsoft Visual Studio Installer Projects"
   Install and restart Visual Studio
   ```

2. **Create Setup Project**
   ```
   File → Add → New Project → Setup Project
   Name: LunionPhotoboothSetup
   ```

3. **Configure Installer**
   ```
   Right-click Setup Project → Add → Project Output
   Select: Primary Output from LunionPhotobooth
   
   Add shortcuts:
   - Desktop shortcut
   - Start Menu shortcut
   
   Set properties:
   - Manufacturer: Lunion
   - Product Name: Lunion Photobooth
   - Version: 1.0.0
   ```

4. **Build Installer**
   ```
   Right-click Setup Project → Build
   Output: Setup.msi in bin\Release folder
   ```

#### Deploy MSI

```
1. Copy Setup.msi to target PC
2. Double-click Setup.msi
3. Follow installation wizard
4. Application installs to Program Files
5. Creates shortcuts automatically
6. Adds to Programs & Features for easy uninstall
```

---

## 🔄 Maintenance

### Updating the Application

#### Option 1: Replace Files (Portable)

```
1. Download new version ZIP
2. Stop photobooth application
3. Backup current installation:
   - Copy ExportedPhotos\ folder
   - Copy appsettings.json
4. Replace all files in C:\PhotoboothApp\
5. Restore backed-up files:
   - ExportedPhotos\ folder
   - appsettings.json (merge changes if needed)
6. Restart application
```

#### Option 2: Reinstall MSI

```
1. Download new Setup.msi
2. Uninstall old version:
   Settings → Apps → Lunion Photobooth → Uninstall
3. Install new version:
   Double-click new Setup.msi
4. Restore configuration:
   Copy appsettings.json to new installation
```

#### Update Checklist

```
Before Update:
[ ] Backup ExportedPhotos folder
[ ] Backup appsettings.json
[ ] Document current version number
[ ] Note any custom configurations
[ ] Test new version on dev PC first

After Update:
[ ] Verify app starts correctly
[ ] Test camera functionality
[ ] Test frame downloads
[ ] Test payment integration
[ ] Test full photo session workflow
[ ] Check exported files are saved correctly
```

---

### Maintaining Multiple PCs

#### Centralized Configuration Management

**Option 1: Shared Configuration File**

```
1. Store appsettings.json on network share:
   \\server\photobooth-config\appsettings.json

2. Modify App.xaml.cs to load from network:
   var configPath = @"\\server\photobooth-config\appsettings.json";

3. All PCs load same configuration
4. Update once, applies to all machines
```

**Option 2: Configuration Management Script**

Create `sync-config.ps1`:

```powershell
# Sync configuration from master PC
$masterConfig = "\\server\photobooth-config\appsettings.json"
$localConfig = "C:\PhotoboothApp\appsettings.json"

if (Test-Path $masterConfig) {
    Copy-Item $masterConfig $localConfig -Force
    Write-Host "✅ Configuration updated from server"
} else {
    Write-Host "❌ Master configuration not found"
}
```

Run on all target PCs to sync configuration.

#### Automated Deployment Script

Create `deploy-to-multiple-pcs.ps1`:

```powershell
# List of target PCs
$targetPCs = @(
    "PHOTOBOOTH-PC-01",
    "PHOTOBOOTH-PC-02",
    "PHOTOBOOTH-PC-03"
)

$sourcePath = "\\server\photobooth-deploy\LunionPhotobooth\"
$destPath = "C:\PhotoboothApp\"

foreach ($pc in $targetPCs) {
    Write-Host "Deploying to $pc..."
  
    # Stop application if running
    Invoke-Command -ComputerName $pc -ScriptBlock {
        Stop-Process -Name "LunionPhotobooth" -Force -ErrorAction SilentlyContinue
    }
    
    # Copy files
    Copy-Item -Path $sourcePath -Destination "\\$pc\C$\PhotoboothApp\" -Recurse -Force
    
    Write-Host "✅ Deployed to $pc"
}

Write-Host "`n✅ Deployment completed for all PCs"
```

#### Best Practices for Multiple PCs

1. **Use Git for Source Control**
   ```
   - Keep private GitHub repository updated
   - Tag releases (v1.0.0, v1.1.0, etc.)
   - Document changes in CHANGELOG.md
   ```

2. **Standardized Installation Path**
   ```
   All PCs: C:\PhotoboothApp\
   Easy to script, maintain, and troubleshoot
   ```

3. **Centralized Photo Storage**
   ```
   Option A: Network share
   - ExportedPhotos → \\server\photobooth-photos\
   
   Option B: Cloud sync
   - Use OneDrive, Dropbox, or Azure File Share
   ```

4. **Remote Management**
   ```
   Install remote access tools:
   - TeamViewer
   - AnyDesk
   - Remote Desktop (Windows Pro)
 ```

5. **Monitoring Script**
   ```powershell
   # Check-PhotoboothHealth.ps1
   $targetPCs = @("PC-01", "PC-02", "PC-03")
   
   foreach ($pc in $targetPCs) {
       $process = Invoke-Command -ComputerName $pc -ScriptBlock {
           Get-Process -Name "LunionPhotobooth" -ErrorAction SilentlyContinue
     }
    
       if ($process) {
           Write-Host "✅ $pc - Running"
       } else {
      Write-Host "❌ $pc - Not Running"
           # Send alert email or restart app
       }
   }
   ```

---

## ⚙️ Configuration

### appsettings.json

```json
{
  "Environment": "Production",
  
  "Supabase": {
    "Url": "https://your-project.supabase.co",
    "Key": "your-supabase-anon-key"
  },
  
  "Midtrans": {
    "ServerKey": "your-midtrans-server-key",
"IsProduction": false
  },
  
  "Backend": {
    "ApiUrl": "http://localhost:5000/api"
  },
  
  "Camera": {
    "DefaultIndex": 0,
    "Resolution": {
    "Width": 1920,
      "Height": 1080
    }
  },
  
  "Session": {
  "TimeoutMinutes": 5,
    "MaxPhotos": 10
  },
  
  "Paths": {
    "ExportPhotos": "ExportedPhotos",
    "FramesCache": "Assets/Frames"
  },
  
  "Logging": {
    "Level": "Info",
    "EnableConsole": true
  }
}
```

### Environment-Specific Configurations

**Development:**
```json
{
  "Environment": "Development",
  "Midtrans": {
    "IsProduction": false
  },
  "Backend": {
    "ApiUrl": "http://localhost:5000/api"
  },
  "Logging": {
    "Level": "Debug"
  }
}
```

**Production:**
```json
{
  "Environment": "Production",
  "Midtrans": {
    "IsProduction": true
  },
  "Backend": {
    "ApiUrl": "https://api.yourserver.com/api"
  },
  "Logging": {
    "Level": "Info"
  }
}
```

---

## 🔒 Kiosk Mode Setup

### Enable Kiosk Mode

**Automatic (on app start):**
```
Kiosk mode automatically enables when app starts
- Blocks touch edge gestures
- Hides taskbar
- Prevents Alt+Tab
```

**Manual (PowerShell):**
```powershell
# Run as Administrator
.\Setup-KioskMode.ps1

Select option 5: "Full Kiosk Setup"
```

### Features

**Blocked:**
- ❌ Swipe from edges
- ❌ Windows key
- ❌ Alt+Tab
- ❌ Ctrl+Alt+Del

**Allowed:**
- ✅ Alt+F4 (keyboard exit)
- ✅ All touch interactions within app

### Disable Kiosk Mode

```powershell
.\Setup-KioskMode.ps1
Select option 2: "Disable Kiosk Mode"
```

Or close app with Alt+F4 (auto-restores settings).

See [KIOSK_MODE.md](KIOSK_MODE.md) for detailed documentation.

---

## 🛠️ Troubleshooting

### Common Issues

#### Camera Not Working

**Issue:** Black screen, camera doesn't initialize

**Solutions:**
```
1. Check camera permissions:
   Settings → Privacy → Camera → Enable for desktop apps

2. Try different camera index:
   Edit appsettings.json:
   "Camera": { "DefaultIndex": 1 }  // Try 0, 1, 2

3. Close other apps using camera:
   Zoom, Teams, Skype, etc.

4. Reconnect USB camera:
   Unplug and plug back in

5. Check Device Manager:
   Ensure camera is recognized and drivers installed
```

#### Application Won't Start

**Issue:** Double-click does nothing, or immediate crash

**Solutions:**
```
1. Install Visual C++ Redistributable:
 https://aka.ms/vs/17/release/vc_redist.x64.exe

2. Check .NET Runtime:
   Should be included in self-contained build
   If framework-dependent, install .NET 8 Desktop Runtime

3. Run as Administrator:
   Right-click → Run as Administrator

4. Check antivirus:
   Add exception for LunionPhotobooth.exe
```

#### Backend API Not Connecting

**Issue:** Payment fails, QR codes don't generate

**Solutions:**
```
1. Verify backend is running:
   Test: http://localhost:5000/api/services in browser

2. Check firewall:
   Windows Firewall → Allow app → Add LunionPhotobooth.exe

3. Correct API URL:
   Edit appsettings.json:
   "Backend": { "ApiUrl": "http://correct-ip:5000/api" }

4. Test network connectivity:
   ping your-backend-server
```

#### Frame Templates Not Downloading

**Issue:** No frames available

**Solutions:**
```
1. Check internet connection

2. Verify Supabase credentials:
   Edit appsettings.json with correct Url and Key

3. Manual frame download:
   Copy frame files to: Assets\Frames\

4. Check Supabase bucket permissions:
   Bucket must be publicly accessible or have correct RLS policies
```

#### Video Creation Fails

**Issue:** No animation.mp4 file created

**Solutions:**
```
1. Install VC++ Redistributable (OpenCV requirement)

2. Check disk space:
   Ensure sufficient space for video encoding

3. Note: Video creation is optional
   App continues without it if it fails

4. Check console output for codec errors:
   May need to install H.264 codec pack
```

### Logs and Debugging

**Console Output:**
```
The app writes detailed logs to console
Keep console window open during troubleshooting
```

**Export Folder:**
```
Check: ExportedPhotos\YYYYMMDD_HHMMSS\
Contains:
- final_with_frame.jpg
- photo_1.jpg, photo_2.jpg, photo_3.jpg
- animation.mp4
```

**Common Console Messages:**
```
✅ Camera initialized successfully
✅ Frame templates loaded
✅ Payment processed
⚠️ Camera initialization failed
⚠️ API request failed
❌ Error: [specific error message]
```

---

## 👨‍💻 Development

### Prerequisites

- **Visual Studio 2022** (Community or higher)
- **.NET 8 SDK**
- **Git** for version control

### Clone Repository

```bash
git clone https://github.com/MichelPT/LunionPhotobooth.git
cd LunionPhotobooth
```

### Open Solution

```
1. Open LunionPhotobooth.sln in Visual Studio
2. Restore NuGet packages (automatic)
3. Build solution (Ctrl+Shift+B)
4. Run (F5)
```

### Project Structure

```
LunionPhotobooth/
├── Assets/   # UI resources
│   ├── Frames/       # Frame templates
│   ├── Fonts/                # Custom fonts
│   ├── IdleScreen/ # Idle screen images
│   └── [Other assets]
├── Services/# Business logic
│   ├── CameraService.cs      # Camera management
│   ├── KioskModeService.cs   # Kiosk mode control
│   ├── FrameService.cs   # Frame template management
│   └── SessionManager.cs     # Session management
├── Views/      # UI pages
│├── Idle/   # Idle screen
│   ├── SelectFrame/          # Frame selection
│   ├── PhotoSession/   # Photo capture
│   ├── Edit/ # Filter & edit
│   ├── Payment/              # Payment & QR
│   └── [Other views]
├── Windows/      # Dialogs
│   └── DownloadFramesWindow/ # Frame download
├── App.xaml.cs               # Application entry
├── MainWindow.xaml.cs# Main window
├── appsettings.json       # Configuration
└── LunionPhotobooth.csproj   # Project file
```

### Key Dependencies

```xml
<PackageReference Include="OpenCvSharp4" Version="4.x.x" />
<PackageReference Include="OpenCvSharp4.runtime.win" Version="4.x.x" />
<PackageReference Include="QRCoder" Version="1.x.x" />
<PackageReference Include="Supabase" Version="0.x.x" />
```

### Build Configurations

**Debug:**
```
- Full logging
- No optimizations
- Easy debugging
```

**Release:**
```
- Optimized code
- Single-file publish
- Ready-to-run compilation
```

### Publishing

**Command Line:**
```bash
dotnet publish -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:PublishReadyToRun=true
```

**Or use script:**
```batch
publish-photobooth.bat
```

### Git Workflow

**Main Branch:**
```bash
# Main branch - production-ready code
git checkout main
git pull origin main
```

**Feature Development:**
```bash
# Create feature branch
git checkout -b feature/new-feature

# Make changes, commit
git add .
git commit -m "Add new feature"

# Push to GitHub
git push origin feature/new-feature

# Create Pull Request on GitHub
# Merge after review
```

**Releases:**
```bash
# Tag release
git tag -a v1.0.0 -m "Release v1.0.0"
git push origin v1.0.0

# GitHub Releases:
# Create release from tag
# Attach LunionPhotobooth-v1.0.0.zip
```

---

## 📊 Deployment Comparison

| Method | Ease of Deployment | Ease of Update | Multi-PC | Best For |
|--------|-------------------|----------------|----------|----------|
| **Portable** | ⭐⭐⭐⭐⭐ | ⭐⭐⭐⭐⭐ | ✅ | Quick deploy, testing |
| **MSI Installer** | ⭐⭐⭐ | ⭐⭐⭐ | ✅ | Professional install |
| **Network Share** | ⭐⭐⭐⭐ | ⭐⭐⭐⭐⭐ | ✅✅✅ | Multiple PCs |
| **Remote Deploy** | ⭐⭐ | ⭐⭐⭐⭐⭐ | ✅✅✅ | Enterprise |

---

## 🎯 Recommended Deployment Strategy

### For Single PC / Demo
```
✅ Use portable deployment
✅ Copy to C:\PhotoboothApp\
✅ Configure appsettings.json
✅ Run directly
```

### For Production Kiosk (1-3 PCs)
```
✅ Use MSI installer
✅ Install Visual C++ Redistributable
✅ Configure kiosk mode
✅ Set up auto-start
✅ Test thoroughly
```

### For Multiple Locations (4+ PCs)
```
✅ Use portable deployment
✅ Store on network share
✅ Centralized configuration
✅ Automated sync scripts
✅ Remote management tools
```

### For Enterprise (10+ PCs)
```
✅ Create custom MSI with config
✅ Use Group Policy deployment
✅ Centralized update server
✅ Monitoring & alerting
✅ Automated rollback capability
```

---

## 📝 Version History

### v1.0.0 (2025-01-15)
- ✅ Initial release
- ✅ Camera optimization
- ✅ Kiosk mode
- ✅ Payment integration
- ✅ Frame templates
- ✅ Video export

See [CHANGELOG.md](CHANGELOG.md) for detailed version history.

---

## 🤝 Support

### Documentation
- [KIOSK_MODE.md](KIOSK_MODE.md) - Kiosk mode guide
- [DEPLOYMENT.md](DEPLOYMENT.md) - Detailed deployment guide
- [API Documentation](docs/API.md) - Backend API reference

### GitHub Issues
For bug reports and feature requests:
https://github.com/MichelPT/LunionPhotobooth/issues

### Contact
- **Developer:** Michel PT
- **Repository:** https://github.com/MichelPT/LunionPhotobooth (Private)

---

## 📄 License

**Private Repository** - All rights reserved.

This is a private repository. Access is restricted to authorized collaborators only.

---

## ✅ Pre-Deployment Checklist

```
Hardware:
[ ] Touchscreen PC (1920x1080)
[ ] USB camera (1080p)
[ ] Stable internet connection
[ ] Sufficient disk space (10GB+)

Software:
[ ] Windows 10/11 (64-bit)
[ ] Visual C++ Redistributable installed
[ ] Antivirus exceptions configured
[ ] Camera privacy permissions enabled

Configuration:
[ ] appsettings.json configured
[ ] Supabase credentials set
[ ] Midtrans API keys set
[ ] Backend API accessible

Testing:
[ ] Camera works
[ ] Frame templates download
[ ] Photo capture works
[ ] Filters apply correctly
[ ] Payment integration works
[ ] QR codes generate
[ ] Export files save correctly
[ ] Video creation works

Kiosk Setup:
[ ] Kiosk mode enabled
[ ] Touch gestures blocked
[ ] Taskbar hidden
[ ] Auto-start configured
[ ] Alt+F4 exit tested
[ ] Sleep mode disabled

Production:
[ ] Staff trained on Alt+F4 exit
[ ] Emergency procedures documented
[ ] Backup system in place
[ ] Maintenance schedule created
```

---

## 🎉 You're Ready!

Your Lunion Photobooth application is now deployed and ready for production use!

For questions or issues, refer to the troubleshooting section or create an issue on GitHub.

**Happy Photo Booth! 📸✨**
