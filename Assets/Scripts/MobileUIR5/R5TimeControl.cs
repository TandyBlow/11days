using UnityEngine;

namespace MobileUIR5
{
    // 统一时钟：模拟时间与 UI/真实时间分离
    public static class R5TimeControl
    {
        public const int MaxIndex = 2;
        public static int SpeedIndex = 1;
        public static bool SettingsOpen;
        public static bool Hold;
        public static bool ModalHold;
        private static int savedForSettings = -1;

        public static float Scale
        {
            get
            {
                if (SettingsOpen || Hold || ModalHold || SpeedIndex <= 0) return 0f;
                return SpeedIndex == 1 ? 1f : 2f;
            }
        }

        public static float SimDeltaTime { get { return Time.deltaTime * Scale; } }
        public static bool SimRunning { get { return Scale > 0f; } }

        public static string Label { get { return SpeedIndex + "×"; } }

        public static void SetIndex(int i)
        {
            SpeedIndex = Mathf.Clamp(i, 0, MaxIndex);
        }

        public static void Cycle()
        {
            SpeedIndex = SpeedIndex >= MaxIndex ? 0 : SpeedIndex + 1;
        }

        public static void OpenSettings()
        {
            if (savedForSettings < 0) savedForSettings = SpeedIndex;
            SettingsOpen = true;
        }

        public static int CloseSettings()
        {
            SettingsOpen = false;
            if (savedForSettings >= 0)
            {
                SpeedIndex = savedForSettings;
                savedForSettings = -1;
            }
            return SpeedIndex;
        }

        public static void Reset()
        {
            SpeedIndex = 1;
            SettingsOpen = false;
            Hold = false;
            ModalHold = false;
            savedForSettings = -1;
        }
    }
}
