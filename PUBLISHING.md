# 📦 Publishing Guide

## Quick Start

1. **Build deployment package:**
   ```cmd
   publish-photobooth.bat
   ```

2. **Output location:**
   ```
   Deploy\LunionPhotobooth\         ← Extracted files
   Deploy\LunionPhotobooth-v1.0.0.zip  ← ZIP archive
   ```

3. **Deploy to target PC:**
   - Copy the entire `LunionPhotobooth` folder to `C:\PhotoboothApp\`
   - Or extract the ZIP file to target location

---

## What the Script Does

### Step 1: Clean
- Removes previous build outputs
- Clears `bin/`, `obj/`, and `Deploy/` folders

### Step 2: Restore
- Downloads and restores NuGet packages
- Ensures all dependencies are available

### Step 3: Build
- Compiles the project in Release configuration
- Validates code compiles without errors

### Step 4: Publish
- Creates self-contained Windows x64 executable
- Includes .NET 8 runtime (no installation needed)
- Optimizes with ReadyToRun compilation
- Outputs single-file executable

### Step 5: Package
- Copies Assets folder (excluding downloaded frames)
- Creates README.txt for users
- Copies configuration template
- Copies kiosk mode script and documentation
- Creates quick launch batch file
- Creates ZIP archive for easy distribution

---

## Output Structure

```
Deploy\LunionPhotobooth\
├── LunionPhotobooth.exe          ← Main application (self-contained)
├── appsettings.template.json     ← Configuration template
├── README.txt       ← User installation guide
├── Run Photobooth.bat            ← Quick launcher
├── Setup-KioskMode.ps1← Kiosk mode configuration
├── KIOSK_MODE.md         ← Kiosk mode documentation
├── Assets\               ← Application resources
│   ├── Fonts\                ← Custom fonts
│   ├── IdleScreen\       ← UI images
│   ├── SharedAssets\            ← Shared UI elements
│   └── [Other asset folders]
└── [DLL files]             ← Required libraries

Deploy\LunionPhotobooth-v1.0.0.zip    ← Complete package
```

---

## Configuration for Deployment

### Before Deployment

1. **Create appsettings.json from template:**
   ```cmd
   cd Deploy\LunionPhotobooth
   copy appsettings.template.json appsettings.json
   ```

2. **Edit appsettings.json with real credentials:**
   ```json
   {
     "Supabase": {
    "Url": "https://your-project.supabase.co",
       "Key": "your-real-supabase-key"
     },
     "Midtrans": {
     "ServerKey": "your-real-midtrans-key",
       "IsProduction": false
   },
   "Backend": {
       "ApiUrl": "http://your-backend-url:5000/api"
     }
   }
   ```

3. **Test locally:**
   ```cmd
   cd Deploy\LunionPhotobooth
   LunionPhotobooth.exe
   ```

### Deployment Options

**Option 1: Copy Folder**
```
1. Copy entire Deploy\LunionPhotobooth\ to USB drive
2. On target PC: Copy to C:\PhotoboothApp\
3. Configure appsettings.json
4. Run LunionPhotobooth.exe
```

**Option 2: Use ZIP**
```
1. Copy Deploy\LunionPhotobooth-v1.0.0.zip to USB drive
2. On target PC: Extract to C:\PhotoboothApp\
3. Configure appsettings.json
4. Run LunionPhotobooth.exe
```

**Option 3: Network Share**
```
1. Copy to \\server\photobooth-deploy\
2. On each PC: Copy from network share to C:\PhotoboothApp\
3. Configure appsettings.json per PC
4. Run LunionPhotobooth.exe
```

---

## Publishing New Versions

### Version Update Workflow

1. **Update version in CHANGELOG.md:**
   ```markdown
   ## [1.1.0] - 2025-01-20
   ### Added
   - New feature description
   ```

2. **Update version in project file (optional):**
   ```xml
   <PropertyGroup>
     <Version>1.1.0</Version>
   </PropertyGroup>
   ```

3. **Build new package:**
   ```cmd
   publish-photobooth.bat
   ```

4. **Rename ZIP file:**
   ```cmd
   ren Deploy\LunionPhotobooth-v1.0.0.zip LunionPhotobooth-v1.1.0.zip
   ```

5. **Tag in Git:**
   ```sh
   git tag -a v1.1.0 -m "Release v1.1.0"
   git push origin v1.1.0
   ```

6. **Create GitHub Release:**
   - Go to GitHub Releases
   - Create new release from tag v1.1.0
   - Attach `LunionPhotobooth-v1.1.0.zip`
   - Add release notes from CHANGELOG.md

---

## Updating Existing Deployments

### Safe Update Process

```cmd
REM On target PC:

REM 1. Stop application
taskkill /IM LunionPhotobooth.exe /F 2>nul

REM 2. Backup current version
xcopy C:\PhotoboothApp\appsettings.json C:\PhotoboothApp\Backup\ /Y
xcopy C:\PhotoboothApp\ExportedPhotos C:\PhotoboothApp\Backup\ExportedPhotos\ /E /I /Y

REM 3. Extract new version
REM Extract LunionPhotobooth-v1.1.0.zip to C:\PhotoboothApp\

REM 4. Restore configuration
copy C:\PhotoboothApp\Backup\appsettings.json C:\PhotoboothApp\appsettings.json /Y

REM 5. Test new version
cd C:\PhotoboothApp
LunionPhotobooth.exe
```

---

## Troubleshooting

### Build Fails

**Error: "dotnet not found"**
```
Solution: Install .NET 8 SDK
Download: https://dotnet.microsoft.com/download/dotnet/8.0
```

**Error: "Restore failed"**
```
Solution: Check internet connection
NuGet packages need to be downloaded
```

**Error: "Build failed"**
```
Solution: Check Visual Studio is installed
Or open solution in Visual Studio and build there
```

### Publish Fails

**Error: "Target runtime not supported"**
```
Solution: Ensure using .NET 8 SDK
Check: dotnet --version
Should be: 8.0.x
```

**Error: "Out of disk space"**
```
Solution: Free up disk space
Self-contained publish creates ~150MB output
```

### ZIP Creation Fails

**Error: "PowerShell command failed"**
```
Solution: Create ZIP manually
Right-click Deploy\LunionPhotobooth folder
→ Send to → Compressed (zipped) folder
→ Rename to LunionPhotobooth-v1.0.0.zip
```

---

## Advanced: Automated Builds

### Create PowerShell Script

Create `build-and-release.ps1`:

```powershell
param(
    [Parameter(Mandatory=$true)]
    [string]$Version
)

# Run publish script
.\publish-photobooth.bat

# Rename ZIP
Rename-Item "Deploy\LunionPhotobooth-v1.0.0.zip" "Deploy\LunionPhotobooth-v$Version.zip"

# Create Git tag
git tag -a "v$Version" -m "Release v$Version"
git push origin "v$Version"

Write-Host "✅ Build complete: Deploy\LunionPhotobooth-v$Version.zip"
Write-Host "📌 Tagged: v$Version"
Write-Host "🚀 Create GitHub Release: https://github.com/MichelPT/LunionPhotobooth/releases/new"
```

**Usage:**
```powershell
.\build-and-release.ps1 -Version "1.1.0"
```

---

## Best Practices

### ✅ Do:
- Run `publish-photobooth.bat` for each release
- Test deployment package before distributing
- Keep configuration separate (don't commit real credentials)
- Document version changes in CHANGELOG.md
- Tag releases in Git
- Create GitHub Releases with ZIP attachments

### ❌ Don't:
- Don't commit `Deploy/` folder to Git
- Don't commit `appsettings.json` with real credentials
- Don't skip testing after publish
- Don't forget to update version numbers
- Don't deploy without backing up target PC first

---

## Quick Reference

| Task | Command |
|------|---------|
| **Build deployment** | `publish-photobooth.bat` |
| **Test locally** | `cd Deploy\LunionPhotobooth` → `LunionPhotobooth.exe` |
| **Create config** | `copy appsettings.template.json appsettings.json` |
| **Deploy** | Copy `Deploy\LunionPhotobooth\` to target PC |
| **Update** | Stop app → Replace files → Restore config |
| **Tag version** | `git tag -a v1.0.0 -m "Release v1.0.0"` |
| **Push tag** | `git push origin v1.0.0` |

---

## File Checklist

After running `publish-photobooth.bat`, verify these files exist:

```
[ ] Deploy\LunionPhotobooth\LunionPhotobooth.exe
[ ] Deploy\LunionPhotobooth\README.txt
[ ] Deploy\LunionPhotobooth\appsettings.template.json
[ ] Deploy\LunionPhotobooth\Setup-KioskMode.ps1
[ ] Deploy\LunionPhotobooth\KIOSK_MODE.md
[ ] Deploy\LunionPhotobooth\Run Photobooth.bat
[ ] Deploy\LunionPhotobooth\Assets\ (folder)
[ ] Deploy\LunionPhotobooth-v1.0.0.zip
```

If any files are missing, check the console output for errors.

---

**Your deployment package is ready!** 🎉📦

For deployment instructions, see [README.md](README.md)
