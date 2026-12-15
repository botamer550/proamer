using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ProTradingApp.Services
{
    public enum NotifyChannel { None, Telegram, Discord }

    public class NotificationResult
    {
        public bool Sent { get; set; }
        public bool DryRun { get; set; }
        public string Summary { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Message { get; set; } = "";
    }

    /// <summary>
    /// Composes trade status messages and delivers them to the channel the user configured.
    /// Dry-run mode composes the exact request and records it without any network call,
    /// which is how this build is tested. Secrets are never written to the log.
    /// </summary>
    public class NotificationService
    {
        private readonly SettingsStore _store;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private readonly List<string> _recent = new();

        /// <summary>
        /// Preview build: the live-send path is compiled out of reach. DryRun is always true here,
        /// so no message can leave the machine even if a channel is configured and enabled.
        /// </summary>
        public const bool LiveSendEnabledInThisBuild = false;

        public bool DryRun { get; set; } = true;
        public IReadOnlyList<string> Recent => _recent;

        public NotificationService(SettingsStore store)
        {
            _store = store;
        }

        public NotifyChannel Channel =>
            _store.Settings.Notifications.Channel switch
            {
                "telegram" => NotifyChannel.Telegram,
                "discord" => NotifyChannel.Discord,
                _ => NotifyChannel.None,
            };

        public bool Enabled => _store.Settings.Notifications.Enabled && Channel != NotifyChannel.None;

        public static string BuildClosedMessage(ClosedTrade t)
        {
            var head = t.State == TradeState.ClosedWin ? "✅ صفقة اتقفلت بمكسب" : t.State == TradeState.ClosedLoss ? "🔻 صفقة اتقفلت بخسارة" : "➖ صفقة اتقفلت متعادلة";
            var sb = new StringBuilder();
            sb.AppendLine(head);
            sb.AppendLine($"{t.Symbol} · {t.DirectionAr} · {t.Volume.ToString("N2", CultureInfo.InvariantCulture)} لوت · {t.Timeframe}");
            sb.AppendLine($"دخول {t.EntryText} · خروج {t.ExitText}");
            sb.AppendLine($"النتيجة: {t.PnlText} · {t.PnlPips.ToString("N1", CultureInfo.InvariantCulture)} نقطة");
            if (!string.IsNullOrEmpty(t.CloseReason)) sb.AppendLine($"سبب الإغلاق: {t.CloseReason}");
            sb.AppendLine($"الوقت: {t.ClosedText} · مدة الصفقة: {t.DurationText}");
            sb.Append("Proamer · بيانات من حسابك المتصل");
            return sb.ToString();
        }

        public static string BuildOpenMessage(Position p)
        {
            var sb = new StringBuilder();
            sb.AppendLine("📈 صفقة جديدة مفتوحة");
            sb.AppendLine($"{p.Symbol} · {p.DirectionAr} · {p.Volume.ToString("N2", CultureInfo.InvariantCulture)} لوت · {p.Timeframe}");
            sb.AppendLine($"دخول {p.EntryText} · وقف {p.SlText} · هدف {p.TpText}");
            sb.AppendLine($"الوقت: {p.OpenedText}");
            sb.Append("Proamer · بيانات من حسابك المتصل");
            return sb.ToString();
        }

        public async Task<NotificationResult> SendTradeClosedAsync(ClosedTrade trade)
        {
            if (!_store.Settings.Notifications.NotifyOnClose) return new NotificationResult { Summary = "التنبيهات على إغلاق الصفقة متوقفة" };
            return await DeliverAsync(BuildClosedMessage(trade)).ConfigureAwait(false);
        }

        public async Task<NotificationResult> SendTradeOpenedAsync(Position position)
        {
            if (!_store.Settings.Notifications.NotifyOnOpen) return new NotificationResult { Summary = "التنبيهات على فتح الصفقة متوقفة" };
            return await DeliverAsync(BuildOpenMessage(position)).ConfigureAwait(false);
        }

        /// <summary>Sends a sample message so the user can check the wiring without a real trade.</summary>
        public async Task<NotificationResult> SendSampleAsync()
        {
            var sample = new ClosedTrade
            {
                Symbol = "XAUUSD", Direction = "BUY", Volume = 0.10, EntryPrice = 2341.20, ExitPrice = 2349.60,
                PnlUsd = 84.00, PnlPips = 84, CloseReason = "TAKE_PROFIT",
                OpenedAt = DateTimeOffset.Now.AddMinutes(-42).ToUnixTimeSeconds(),
                ClosedAt = DateTimeOffset.Now.ToUnixTimeSeconds(),
            };
            var result = await DeliverAsync(BuildClosedMessage(sample)).ConfigureAwait(false);
            result.Summary = "رسالة تجريبية: " + result.Summary;
            return result;
        }

        public async Task<NotificationResult> DeliverAsync(string message)
        {
            var result = new NotificationResult { Message = message };
            if (!LiveSendEnabledInThisBuild) DryRun = true;
            var channel = Channel;

            if (channel == NotifyChannel.None)
            {
                result.Summary = "مفيش قناة مختارة";
                return result;
            }

            if (channel == NotifyChannel.Telegram)
            {
                var token = _store.GetTelegramToken();
                var chatId = _store.Settings.Notifications.TelegramChatId;
                if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chatId))
                {
                    result.Summary = "توكن البوت أو الـchat id ناقص";
                    return result;
                }

                var url = $"https://api.telegram.org/bot{token}/sendMessage";
                var body = JsonSerializer.Serialize(new { chat_id = chatId, text = message, disable_web_page_preview = true });
                if (DryRun)
                {
                    result.DryRun = true;
                    result.Summary = "تجربة جافة: رسالة Telegram اتجهّزت وما اتبعتتش";
                    result.Detail = $"POST https://api.telegram.org/bot<TOKEN>/sendMessage\nchat_id={chatId}\n\n{message}";
                    Record(result);
                    return result;
                }

                try
                {
                    using var content = new StringContent(body, Encoding.UTF8, "application/json");
                    using var resp = await _http.PostAsync(url, content).ConfigureAwait(false);
                    var respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    result.Sent = resp.IsSuccessStatusCode;
                    result.Summary = resp.IsSuccessStatusCode ? "اتبعتت على Telegram" : $"Telegram رفض الرسالة ({(int)resp.StatusCode})";
                    result.Detail = SafeTelegramDetail(respText);
                }
                catch (Exception ex)
                {
                    result.Summary = "فشل الإرسال على Telegram: " + ex.GetType().Name;
                }
                Record(result);
                return result;
            }

            // Discord webhook
            var webhook = _store.GetDiscordWebhook();
            if (string.IsNullOrWhiteSpace(webhook))
            {
                result.Summary = "رابط الـwebhook بتاع Discord ناقص";
                return result;
            }

            var payload = JsonSerializer.Serialize(new { content = message, username = "Proamer" });
            if (DryRun)
            {
                result.DryRun = true;
                result.Summary = "تجربة جافة: رسالة Discord اتجهّزت وما اتبعتتش";
                result.Detail = $"POST {MaskWebhook(webhook)}\n\n{message}";
                Record(result);
                return result;
            }

            try
            {
                using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                using var resp = await _http.PostAsync(webhook, content).ConfigureAwait(false);
                result.Sent = resp.IsSuccessStatusCode;
                result.Summary = resp.IsSuccessStatusCode ? "اتبعتت على Discord" : $"Discord رفض الرسالة ({(int)resp.StatusCode})";
            }
            catch (Exception ex)
            {
                result.Summary = "فشل الإرسال على Discord: " + ex.GetType().Name;
            }
            Record(result);
            return result;
        }

        /// <summary>
        /// Strips emoji and pictographs so the in-app preview renders on any Windows install
        /// (and in the design harness, where no emoji font exists). The message actually sent
        /// keeps its emoji.
        /// </summary>
        public static string ForDisplay(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length);
            foreach (var ch in text)
            {
                if (char.IsSurrogate(ch)) continue;
                if (ch >= 0x2190 && ch <= 0x2BFF) continue;   // arrows, misc symbols, dingbats
                if (ch >= 0xFE00 && ch <= 0xFE0F) continue;   // variation selectors
                if (ch >= 0x200E && ch <= 0x200F) continue;   // bidi marks
                sb.Append(ch);
            }
            return sb.ToString();
        }

        private static string MaskWebhook(string url)
        {
            var idx = url.LastIndexOf('/');
            return idx > 20 ? url.Substring(0, 20) + ".../" + "****" : "https://discord.com/api/webhooks/****";
        }

        private static string SafeTelegramDetail(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("description", out var d)) return d.GetString() ?? "";
            }
            catch { }
            return "";
        }

        private void Record(NotificationResult result)
        {
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {result.Summary}";
            _recent.Insert(0, line);
            while (_recent.Count > 40) _recent.RemoveAt(_recent.Count - 1);
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Proamer", "logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "notifications.log"), line + Environment.NewLine);
            }
            catch { }
        }
    }
}
