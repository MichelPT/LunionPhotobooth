# 🔒 Kiosk Mode - Touch Gesture Lock

## Overview

Your photobooth app now includes **kiosk mode** functionality that prevents users from exiting the application using touch gestures (edge swipes), while still allowing exit via **Alt+F4** keyboard shortcut.

---

## 🎯 Features

### ✅ What's Blocked:
- ❌ **Swipe from left/right edge** (shows desktop/taskbar)
- ❌ **Swipe from top** (minimizes app)
- ❌ **Touch/click outside app** (prevents deactivation)
- ❌ **Windows key** (brings up Start menu)
- ❌ **Ctrl+Alt+Del** (Task Manager disabled)
- ❌ **Alt+Tab** (task switching blocked)
- ❌ **Three-finger swipe** (tablet mode gestures)

### ✅ What Still Works:
- ✅ **Alt+F4** (keyboard exit - emergency exit for staff)
- ✅ **Touch within app** (all UI interactions work normally)
- ✅ **Multi-touch** (pinch, zoom if implemented)

---

## 🚀 Quick Start

1. **Run app normally** - Kiosk mode automatically enables
2. **Touch interactions work** - Users can use the photobooth
3. **Edge swipes blocked** - Cannot exit via touch
4. **Press Alt+F4** - Staff can exit with keyboard

**That's it! No additional configuration needed.**

---

## 📋 Files Created

1. **MainWindow.xaml.cs** - Window-level protection
2. **Services/KioskModeService.cs** - System-level protection
3. **App.xaml.cs** - Auto-enable/disable on startup/exit
4. **Setup-KioskMode.ps1** - PowerShell configuration script
5. **KIOSK_MODE.md** - This documentation

---

## ✅ Testing

**Try these touch gestures - all should be blocked:**
- Swipe from left edge
- Swipe from right edge
- Swipe from top
- Three-finger swipe

**Exit the app:**
- Press Alt+F4 (keyboard required)

**Settings automatically restore when app closes!**

---

Your photobooth is now **touch-locked** and kiosk-ready! 🎉📸🔒
