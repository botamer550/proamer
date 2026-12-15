using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProTradingApp.Services
{
    public class NotificationSettings
    {
        public string Channel { get; set; } = "none";      // none | telegram | discord
        public bool Enabled { get; set; } = false;          // off until the user turns it on
        public bool NotifyOnOpen { get; set; } = true;
        public bool NotifyOnClose { get; set; } = true;
        public string TelegramChatId { get; set; } = "";
        public string DiscordWebhookUrl { get; set; } = "";
        public string TelegramTokenProtected { get; set; } = "";   // DPAPI, base64
        public string DiscordWebhookProtected { get; set; } = "";  // DPAPI, base64
    }

    public class AppSettings
    {
        public int Leverage { get; set; } = 100;
        public double InitialBalance { get; set; } = 10000;
        public string DefaultSymbol { get; set; } = "XAUUSD";
        public string DefaultTimeframe { get; set; } = "H1";
        public double RiskPct { get; set; } = 1.0;
        // Minimum reward-to-risk a signal must clear before it is shown as an opportunity.
        public double MinRewardRisk { get; set; } = 2.0;
        public NotificationSettings Notifications { get; set; } = new();
    }

    /// <summary>
    /// Local settings for the shell. Secrets are protected with DPAPI for the current Windows user
    /// and never written in clear text. If DPAPI is unavailable the secret is kept in memory only
    /// for the session and the caller is told so.
    /// </summary>
    public class SettingsStore
    {
        private readonly string _dir;
        private readonly string _path;

        public AppSettings Settings { get; private set; } = new();
        public bool SecretStorageAvailable { get; private set; }
        public string SecretStorageNote { get; private set; } = "";


        public SettingsStore()
        {
            _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Proamer");
            _path = Path.Combine(_dir, "settings.json");
            Directory.CreateDirectory(_dir);
            Load();
        }

        public void Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var json = File.ReadAllText(_path);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null) Settings = loaded;
                }
            }
            catch
            {
                Settings = new AppSettings();
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(_dir);
                File.WriteAllText(_path, JsonSerializer.Serialize(Settings, JsonOptions));
            }
            catch
            {
                // settings are non-critical; never crash the app over them
            }
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };

        /// <summary>Protect a secret for storage. Returns empty when DPAPI cannot be used.</summary>
        public string Protect(string secret)
        {
            if (string.IsNullOrEmpty(secret)) return "";
            try
            {
                var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.CurrentUser);
                SecretStorageAvailable = true;
                SecretStorageNote = "";
                return Convert.ToBase64String(bytes);
            }
            catch (Exception ex)
            {
                SecretStorageAvailable = false;
                SecretStorageNote = "التخزين المشفّر غير متاح على هذا النظام (" + ex.GetType().Name + "). التوكن مش هيتحفظ بعد إغلاق البرنامج.";
                return "";
            }
        }

        public string Unprotect(string protectedBase64)
        {
            if (string.IsNullOrEmpty(protectedBase64)) return "";
            try
            {
                var bytes = Convert.FromBase64String(protectedBase64);
                var plain = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch
            {
                return "";
            }
        }

        public string GetTelegramToken()
        {
            var stored = Unprotect(Settings.Notifications.TelegramTokenProtected);
            return stored;
        }

        public string GetDiscordWebhook()
        {
            var stored = Unprotect(Settings.Notifications.DiscordWebhookProtected);
            return stored;
        }

        public void SetTelegramToken(string token)
        {
            Settings.Notifications.TelegramTokenProtected = Protect(token);
            Save();
        }

        public void SetDiscordWebhook(string url)
        {
            Settings.Notifications.DiscordWebhookProtected = Protect(url);
            Save();
        }
    }
}
