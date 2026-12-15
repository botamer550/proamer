using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace ProTradingApp
{
    public partial class SplashWindow : Window
    {
        public SplashWindow()
        {
            InitializeComponent();
        }

        public void UpdateProgress(string message, int percent)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = message;

                // Animate progress bar
                var widthAnimation = new DoubleAnimation
                {
                    To = 280 * (percent / 100.0),
                    Duration = TimeSpan.FromMilliseconds(300),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                ProgressBar.BeginAnimation(WidthProperty, widthAnimation);

                PercentText.Text = $"{percent}%";
            });
        }
    }
}