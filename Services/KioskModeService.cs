using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PhotoboothApp.Services
{
  /// <summary>
    /// Service to enable/disable Windows edge gestures and system features for kiosk mode
    /// </summary>
    public class KioskModeService
  {
        private static KioskModeService? _instance;
      public static KioskModeService Instance => _instance ??= new KioskModeService();

        // Windows API declarations
        [DllImport("user32.dll")]
      private static extern int SystemParametersInfo(int uiAction, int uiParam, IntPtr pvParam, int fWinIni);

        private const int SPI_SETWORKAREA = 0x002F;
        private const int SPIF_SENDCHANGE = 0x02;

        private bool _edgeGesturesDisabled = false;

        private KioskModeService() { }

    /// <summary>
  /// Disable Windows edge gestures (swipe from edge)
        /// </summary>
        public bool DisableEdgeGestures()
        {
     if (_edgeGesturesDisabled) return true;

    try
{
   // Disable edge swipe gestures via registry
          using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\ImmersiveShell\EdgeUI"))
           {
   if (key != null)
     {
                 key.SetValue("DisableTLCorner", 1, RegistryValueKind.DWord);
        key.SetValue("DisableTRCorner", 1, RegistryValueKind.DWord);
      key.SetValue("DisableCharmsHint", 1, RegistryValueKind.DWord);
     key.SetValue("DisableBRCorner", 1, RegistryValueKind.DWord);
        Console.WriteLine("✅ Edge gestures disabled via registry");
            }
    }

    // Disable Windows key
         using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\System"))
                {
          if (key != null)
 {
   key.SetValue("DisableTaskMgr", 1, RegistryValueKind.DWord);
Console.WriteLine("✅ Task Manager disabled");
   }
 }

      _edgeGesturesDisabled = true;
 return true;
    }
            catch (Exception ex)
       {
      Console.WriteLine($"⚠️ Failed to disable edge gestures: {ex.Message}");
        return false;
            }
   }

        /// <summary>
        /// Re-enable Windows edge gestures
        /// </summary>
        public bool EnableEdgeGestures()
        {
      if (!_edgeGesturesDisabled) return true;

            try
   {
                // Re-enable edge swipe gestures
  using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\ImmersiveShell\EdgeUI", true))
  {
         if (key != null)
         {
             key.DeleteValue("DisableTLCorner", false);
      key.DeleteValue("DisableTRCorner", false);
  key.DeleteValue("DisableCharmsHint", false);
 key.DeleteValue("DisableBRCorner", false);
Console.WriteLine("✅ Edge gestures re-enabled");
      }
      }

        // Re-enable Windows key and Task Manager
             using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\System", true))
      {
  if (key != null)
      {
       key.DeleteValue("DisableTaskMgr", false);
             Console.WriteLine("✅ Task Manager re-enabled");
             }
    }

    _edgeGesturesDisabled = false;
         return true;
  }
        catch (Exception ex)
            {
    Console.WriteLine($"⚠️ Failed to enable edge gestures: {ex.Message}");
        return false;
            }
   }

        /// <summary>
        /// Disable Windows 10/11 tablet mode gestures
        /// </summary>
        public bool DisableTabletModeGestures()
     {
            try
      {
     using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad"))
          {
            if (key != null)
        {
   key.SetValue("AAPThreshold", 0, RegistryValueKind.DWord);
     key.SetValue("Enabled", 0, RegistryValueKind.DWord);
          Console.WriteLine("✅ Tablet mode gestures disabled");
   return true;
         }
         }
            }
            catch (Exception ex)
     {
                Console.WriteLine($"⚠️ Failed to disable tablet gestures: {ex.Message}");
     }

   return false;
  }

  /// <summary>
        /// Re-enable Windows 10/11 tablet mode gestures
   /// </summary>
        public bool EnableTabletModeGestures()
        {
            try
            {
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad", true))
    {
       if (key != null)
    {
        key.DeleteValue("AAPThreshold", false);
     key.DeleteValue("Enabled", false);
   Console.WriteLine("✅ Tablet mode gestures re-enabled");
    return true;
       }
    }
    }
            catch (Exception ex)
            {
Console.WriteLine($"⚠️ Failed to enable tablet gestures: {ex.Message}");
            }

            return false;
        }
    }
}
