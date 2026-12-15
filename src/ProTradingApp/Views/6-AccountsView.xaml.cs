using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using ProTradingApp.Services;

namespace ProTradingApp.Views
{
    public partial class AccountsView : UserControl
    {
        private readonly SettingsStore _store;
        private readonly Dictionary<int, RadioButton> _leverageChips = new();
        private int _leverage = 100;

        public event Action? RestartServerRequested;

        public AccountsView(SettingsStore store)
        {
            _store = store;
            InitializeComponent();
            BuildChips();
            Load();
#if SIMULATION_ONLY
            // Preview build: nothing here can hold or send a real credential.
            AccountIdBox.IsEnabled = false;
            ApiKeyBox.IsEnabled = false;
            foreach (var chip in ProviderChips.Children.OfType<RadioButton>()) chip.IsHitTestVisible = false;
            foreach (var chip in EnvChips.Children.OfType<RadioButton>()) chip.IsHitTestVisible = false;
            SaveStatus.Text = "نسخة محاكاة: الرافعة والمخاطرة بتتحفظ محليًا، لكن مفيش اتصال بحساب حقيقي في النسخة دي.";
            // This package has no server at all, so it must not describe one.
            ApiFootnote.Text = "النسخة دي محاكاة بالكامل: مفيش خادم ولا اتصال بأي مزوّد، والخانات اللي فوق للعرض بس. ربط الحساب هيبقى في نسخة الربط الفعلي.";
#endif
        }

        private void BuildChips()
        {
            foreach (var lev in new[] { 10, 30, 50, 100, 200, 500 })
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Leverage",
                    Content = "1:" + lev,
                    IsChecked = lev == _store.Settings.Leverage,
                };
                var value = lev;
                chip.Checked += (_, _) => _leverage = value;
                _leverageChips[lev] = chip;
                LeverageChips.Children.Add(chip);
            }

            foreach (var provider in new[] { "OANDA", "MetaAPI", "MT5 Bridge" })
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Provider",
                    Content = provider,
                    IsChecked = provider == "OANDA",
                };
                ProviderChips.Children.Add(chip);
            }

            foreach (var env in new[] { "Demo", "Live" })
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Env",
                    Content = env,
                    IsChecked = env == "Demo",
                };
                EnvChips.Children.Add(chip);
            }
        }

        private void Load()
        {
            _leverage = _store.Settings.Leverage;
            RiskBox.Text = _store.Settings.RiskPct.ToString("0.0");
            BalanceBox.Text = _store.Settings.InitialBalance.ToString("0");
            GateBox.Text = _store.Settings.MinRewardRisk.ToString("0.0");
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            _store.Settings.Leverage = _leverage;
            if (double.TryParse(RiskBox.Text, out var risk) && risk > 0 && risk <= 10) _store.Settings.RiskPct = risk;
            if (double.TryParse(BalanceBox.Text, out var bal) && bal >= 100) _store.Settings.InitialBalance = bal;
            if (double.TryParse(GateBox.Text, out var gate) && gate >= 0.5 && gate <= 10) _store.Settings.MinRewardRisk = gate;
            _store.Save();
            SaveStatus.Text = $"اتحفظت: رافعة 1:{_leverage} · مخاطرة {_store.Settings.RiskPct:0.0}% · رصيد ابتدائي {_store.Settings.InitialBalance:0} $ · حد R:R 1:{_store.Settings.MinRewardRisk:0.0}. " +
                              "الحد بيتطبق على المسح الجاي في تبويب التحليل. " +
                              "الرافعة بتتطبق بعد إعادة تشغيل الخادم.";
        }

        private void Restart_Click(object sender, RoutedEventArgs e)
        {
            RestartServerRequested?.Invoke();
        }

        public int Leverage => _leverage;
    }
}
