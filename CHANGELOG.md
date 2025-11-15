# Changelog

All notable changes to Lunion Photobooth will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [Unreleased]

### Planned Features
- [ ] Multi-language support (Indonesian, English)
- [ ] Cloud photo storage integration
- [ ] Advanced photo effects (AI filters)
- [ ] Social media sharing (Instagram, Facebook)
- [ ] Thermal printer support
- [ ] Video boomerang mode
- [ ] Green screen background replacement
- [ ] Analytics dashboard

---

## [1.0.0] - 2025-01-15

### Added
- ✅ **Camera System**
  - Real-time camera feed with OpenCV
  - Parallel camera initialization (no startup delay)
  - 1920x1080 resolution support
  - Automatic camera detection
  - Preview during countdown

- ✅ **Frame Templates**
  - Multiple frame designs with JSON layouts
  - Shape masking support (Circle, Polygon, Trapezoid, Rectangle)
  - Supabase integration for frame storage
  - Automatic frame download on first run
  - Frame categorization

- ✅ **Photo Session**
  - Multi-photo capture (1-10 photos per session)
  - 3-second countdown timer
  - Live preview in frame slots
  - Photo retake functionality
  - Slot-by-slot photo replacement

- ✅ **Photo Editing**
  - Filter system (Grayscale, Sepia, Vintage, Warm, Cool)
  - Preview before saving
  - High-quality export (95% JPEG quality)

- ✅ **Export System**
  - Final composite image with frame (JPG)
  - Individual photos saved separately (uncropped, original aspect ratio)
  - MP4 video slideshow (H.264 codec, 30fps)
  - Organized folders with timestamps
  - No metadata files (user-friendly output)

- ✅ **Payment Integration**
  - Midtrans QRIS payment support
  - Real-time payment status checking
  - QR code generation
  - Auto-navigation after payment
  - Payment simulation for testing

- ✅ **Voucher System**
  - Discount code validation via Supabase
  - Percentage and fixed amount discounts
  - Expiry date checking
  - Price display with original/discounted amounts

- ✅ **Pricing System**
  - Base price + additional print pricing
  - API-based price calculation
  - Real-time price updates
  - Quantity selector (1-10 prints)
  - Display original price with strikethrough when discounted

- ✅ **Kiosk Mode**
  - Touch gesture blocking (edge swipes)
  - Taskbar hiding
  - Alt+F4 keyboard exit only
  - Automatic settings restore on exit
  - PowerShell configuration script

- ✅ **Session Management**
  - 5-minute session timeout
  - Automatic cleanup
  - Session timer display
  - Idle screen return

- ✅ **QR Code Download**
  - Generate QR for photo download
  - Display QR after printing/sending
  - Automatic navigation flow

- ✅ **User Interface**
  - Touch-optimized design
  - Full HD (1920x1080) support
  - Custom fonts (IM Fell DW Pica SC)
  - Responsive layouts
  - Idle screen with attractions

- ✅ **Technical Features**
  - .NET 8 WPF application
  - OpenCvSharp for image processing
  - Supabase backend integration
  - Modular architecture
  - Comprehensive error handling
  - Console logging throughout

### Technical Details

**Camera Optimization:**
```
- Parallel initialization (background thread)
- 3-frame warmup (down from 5)
- No sleep delays
- Timeout protection (5 seconds)
- Graceful fallback if camera not ready
```

**Photo Storage:**
```
ExportedPhotos/YYYYMMDD_HHMMSS/
├── final_with_frame.jpg (composite with frame)
├── photo_1.jpg (original camera photo, uncropped)
├── photo_2.jpg (original camera photo, uncropped)
├── photo_3.jpg (original camera photo, uncropped)
└── animation.mp4 (video slideshow, H.264)
```

**Video Export:**
```
- Codec: H.264/AVC1
- FPS: 30
- Duration: 0.5 seconds per photo
- Resolution: Original camera (1920x1080)
- No stretching (preserves aspect ratio)
- Fallback to mp4v if H.264 fails
```

**Kiosk Mode Protection:**
```
- Registry-based edge gesture disabling
- WndProc hook for window messages
- Taskbar hide/show via Win32 API
- Automatic cleanup on app exit
- PowerShell script for advanced setup
```

### Dependencies

```
- .NET 8.0 (Desktop Runtime)
- OpenCvSharp4 (4.x.x)
- OpenCvSharp4.runtime.win (4.x.x)
- QRCoder (1.x.x)
- Supabase (0.x.x)
- Visual C++ Redistributable 2015-2022
```

### Known Issues

- ⚠️ Video creation requires Visual C++ Redistributable
- ⚠️ Some cameras may need 2-3 seconds to initialize
- ⚠️ Kiosk mode requires registry access (may need admin rights)
- ⚠️ Frame download requires active internet connection

### Breaking Changes

None (initial release)

---

## Development Milestones

### Sprint 1: Core Functionality
- [x] Project setup
- [x] Camera integration
- [x] Basic photo capture
- [x] Frame system foundation

### Sprint 2: User Experience
- [x] UI design
- [x] Touch optimization
- [x] Session management
- [x] Idle screen

### Sprint 3: Backend Integration
- [x] Supabase integration
- [x] Frame template system
- [x] Payment integration
- [x] Voucher system

### Sprint 4: Photo Processing
- [x] Filter system
- [x] Video export
- [x] Export organization
- [x] Quality optimization

### Sprint 5: Kiosk Mode & Deployment
- [x] Touch gesture blocking
- [x] Kiosk mode service
- [x] Deployment scripts
- [x] Documentation

---

## Version Numbering

**Format:** MAJOR.MINOR.PATCH

- **MAJOR**: Incompatible API changes
- **MINOR**: New features (backward compatible)
- **PATCH**: Bug fixes (backward compatible)

**Examples:**
- 1.0.0 → Initial release
- 1.1.0 → Add new filter
- 1.0.1 → Fix camera bug
- 2.0.0 → Major rewrite

---

## Upgrade Guide

### From v0.x.x to v1.0.0

**Not applicable** (initial release)

---

## Contributors

- **Michel PT** - Lead Developer
- GitHub: https://github.com/MichelPT

---

## Support

For issues or feature requests:
https://github.com/MichelPT/LunionPhotobooth/issues

---

**Last Updated:** 2025-01-15
