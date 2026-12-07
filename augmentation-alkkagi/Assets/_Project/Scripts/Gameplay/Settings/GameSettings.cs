using System;
using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Settings
{
    /// <summary>
    /// Player-facing options, persisted per device (PlayerPrefs; IndexedDB on WebGL).
    /// Developer tuning lives in GameConfig.Feel; an effect plays only if both allow it.
    /// </summary>
    public static class GameSettings
    {
        private const string SfxVolumeKey = "settings.sfxVolume";
        private const string BgmVolumeKey = "settings.bgmVolume";
        private const string ScreenShakeKey = "settings.screenShake";
        private const string HitStopKey = "settings.hitStop";
        private const string NicknameKey = "settings.nickname";

        private const float DefaultSfxVolume = 1f;
        private const float DefaultBgmVolume = 0.7f;
        private const bool DefaultScreenShake = true;
        private const bool DefaultHitStop = true;

        private static bool _loaded;
        private static float _sfxVolume;
        private static float _bgmVolume;
        private static bool _screenShake;
        private static bool _hitStop;
        private static string _nickname;

        public static event Action Changed;

        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfxVolume; }
            set { EnsureLoaded(); _sfxVolume = Mathf.Clamp01(value); Save(); }
        }

        public static float BgmVolume
        {
            get { EnsureLoaded(); return _bgmVolume; }
            set { EnsureLoaded(); _bgmVolume = Mathf.Clamp01(value); Save(); }
        }

        public static bool ScreenShake
        {
            get { EnsureLoaded(); return _screenShake; }
            set { EnsureLoaded(); _screenShake = value; Save(); }
        }

        public static bool HitStop
        {
            get { EnsureLoaded(); return _hitStop; }
            set { EnsureLoaded(); _hitStop = value; Save(); }
        }

        /// <summary>Name shown to other players online. Empty until the player picks one.</summary>
        public static string Nickname
        {
            get { EnsureLoaded(); return _nickname; }
        }

        public static bool HasNickname => !string.IsNullOrEmpty(Nickname);

        /// <summary>Saves the name if it follows PlayerName rules; returns false and keeps the old one otherwise.</summary>
        public static bool TrySetNickname(string raw)
        {
            EnsureLoaded();
            if (!PlayerName.TryNormalize(raw, out string name)) return false;
            _nickname = name;
            Save();
            return true;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume);
            _bgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, DefaultBgmVolume);
            _screenShake = PlayerPrefs.GetInt(ScreenShakeKey, DefaultScreenShake ? 1 : 0) != 0;
            _hitStop = PlayerPrefs.GetInt(HitStopKey, DefaultHitStop ? 1 : 0) != 0;
            _nickname = PlayerPrefs.GetString(NicknameKey, string.Empty);
            _loaded = true;
        }

        private static void Save()
        {
            PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
            PlayerPrefs.SetFloat(BgmVolumeKey, _bgmVolume);
            PlayerPrefs.SetInt(ScreenShakeKey, _screenShake ? 1 : 0);
            PlayerPrefs.SetInt(HitStopKey, _hitStop ? 1 : 0);
            PlayerPrefs.SetString(NicknameKey, _nickname);
            // WebGL only flushes PlayerPrefs to IndexedDB on Save.
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // Re-read from disk each play session when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _loaded = false;
            Changed = null;
        }
    }
}
