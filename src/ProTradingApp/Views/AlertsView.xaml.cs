using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ProTradingApp.Services;

namespace ProTradingApp.Views
{
    public partial class AlertsView : UserControl
    {
        private readonly SettingsStore _store;
        private readonly NotificationService _notifications;
        private readonly Dictionary<string, RadioButton> _chips = new();
        private string _channel;

        public AlertsView(SettingsStore store, NotificationService notifications)
        {
            _store = store;
            _notifications = notifications;
            InitializeComponent();
            BuildChips();
            Load();
            UpdatePreview();
#if SIMULATION_ONLY
            // Preview build: token fields are shown but cannot accept a real secret.
            TelegramTokenBox.IsEnabled = false;
            DiscordWebhookBox.IsEnabled = false;
            TelegramChatBox.IsEnabled = false;
            EnableCheck.IsEnabled = false;
            StatusText.Text = "نسخة محاكاة: التوكن والـID هيبقوا متاحين في نسخة الربط الفعلي. هنا الرسالة بتتجهّز وتظهر في السجل من غير إرسال.";
#endif
        }

        private void BuildChips()
        {
            foreach (var (key, label) in new[] { ("none", "بدون"), ("telegram", "Telegram"), ("discord", "Discord") })
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Channel",
                    Content = label,
                    IsChecked = key == _store.Settings.Notifications.Channel,
                };
                var value = key;
                chip.Checked += (_, _) => { _channel = value; UpdatePreview(); };
                _chips[key] = chip;
                ChannelChips.Children.Add(chip);
            }
        }

        private void Load()
        {
            var n = _store.Settings.Notifications;
            _channel = string.IsNullOrEmpty(n.Channel) ? "none" : n.Channel;
            TelegramChatBox.Text = n.TelegramChatId;
            DiscordWebhookBox.Password = _store.GetDiscordWebhook();
            if (!string.IsNullOrEmpty(_store.GetTelegramToken())) TelegramTokenBox.Password = _store.GetTelegramToken();
            EnableCheck.IsChecked = n.Enabled;
            OnOpenCheck.IsChecked = n.NotifyOnOpen;
            OnCloseCheck.IsChecked = n.NotifyOnClose;
            UpdateState();
        }

        private void UpdateState()
        {
            var on = _store.Settings.Notifications.Enabled && _channel != "none";
            StateDot.Fill = on
                ? (System.Windows.Media.Brush)FindResource("EmeraldBrush")
                : (System.Windows.Media.Brush)FindResource("MutedBrush");
            StateText.Text = on
                ? "التنبيهات مفعّلة · " + (_channel == "telegram" ? "Telegram" : "Discord")
                : "التنبيهات متوقفة";
            DryRunBadge.Text = "محاكاة · مفيش إرسال";
            DryRunBadge.Foreground = (System.Windows.Media.Brush)FindResource("BlueBrush");
        }

        private void UpdatePreview()
        {
            var sample = new ClosedTrade
            {
                Symbol = "XAUUSD", Direction = "BUY", Volume = 0.10, EntryPrice = 2341.20, ExitPrice = 2349.60,
                PnlUsd = 84.00, PnlPips = 84, CloseReason = "TAKE_PROFIT",
                OpenedAt = DateTimeOffset.Now.AddMinutes(-42).ToUnixTimeSeconds(),
                ClosedAt = DateTimeOffset.Now.ToUnixTimeSeconds(),
            };
            PreviewText.Text = NotificationService.ForDisplay(NotificationService.BuildClosedMessage(sample));
            UpdateState();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var n = _store.Settings.Notifications;
            n.Channel = _channel;
            n.Enabled = EnableCheck.IsChecked == true;
            n.NotifyOnOpen = OnOpenCheck.IsChecked == true;
            n.NotifyOnClose = OnCloseCheck.IsChecked == true;
            n.TelegramChatId = TelegramChatBox.Text.Trim();
            _store.Save();

            if (!string.IsNullOrEmpty(TelegramTokenBox.Password))
                _store.SetTelegramToken(TelegramTokenBox.Password.Trim());
            if (!string.IsNullOrEmpty(DiscordWebhookBox.Password))
                _store.SetDiscordWebhook(DiscordWebhookBox.Password.Trim());

            var note = _store.SecretStorageAvailable ? "التوكن اتحفظ مشفّر." : _store.SecretStorageNote;
            StatusText.Text = "اتحفظت الإعدادات. " + note;
            UpdateState();
            RefreshLog();
        }

        private async void Test_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "جاري تجهيز الرسالة التجريبية...";
            var result = await _notifications.SendSampleAsync();
            StatusText.Text = result.Summary;
            RefreshLog();
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            _store.Settings.Notifications.TelegramTokenProtected = "";
            _store.Settings.Notifications.DiscordWebhookProtected = "";
            _store.Save();
            TelegramTokenBox.Password = "";
            DiscordWebhookBox.Password = "";
            StatusText.Text = "اتمسح التوكن من الجهاز.";
            UpdateState();
        }

        public void RefreshLog()
        {
            LogList.ItemsSource = null;
            LogList.ItemsSource = new List<string>(_notifications.Recent);
        }

        public void Notify(string summary)
        {
            StatusText.Text = summary;
            RefreshLog();
        }
    }
}
