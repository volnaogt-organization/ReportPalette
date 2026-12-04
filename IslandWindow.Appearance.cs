using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HotkeyApp
{
    /// <summary>
    /// Внешний вид острова: цвет и прозрачность таблетки и раскрытого окна
    /// (вкладка «Настройки»), запуск отдельного окна калькулятора.
    /// Ползунки применяются вживую на каждом движении, а сохраняются
    /// только когда пользователь отпустил бегунок — иначе конфиг писался
    /// бы на диск десятки раз в секунду.
    /// </summary>
    public partial class IslandWindow
    {
        /// <summary>Пресеты цвета фона (тёмные — текст на острове белый).</summary>
        private static readonly string[] AppearancePresets =
        {
            "#252525", "#101010", "#1E3A5F", "#2D1B4E", "#1B4332", "#4A2020", "#3A3A3A"
        };

        // Пока true, обработчики слайдеров не срабатывают (идёт инициализация)
        private bool _appearanceInit;

        private CalculatorWindow? _calc;

        /// <summary>Вызывается из конструктора: собрать свотчи, выставить
        /// слайдеры, подписать сохранение на отпускание бегунка.</summary>
        private void InitAppearance()
        {
            BuildSwatches(PillColors, isPill: true);
            BuildSwatches(ExpandedColors, isPill: false);

            _appearanceInit = true;
            PillOpacity.Value = Math.Clamp(_settings.IslandPillOpacity, 0.3, 1.0) * 100;
            ExpandedOpacity.Value = Math.Clamp(_settings.IslandExpandedOpacity, 0.3, 1.0) * 100;
            _appearanceInit = false;

            PillOpacity.PreviewMouseLeftButtonUp += (_, _) =>
                SaveIslandSettings(s => s.IslandPillOpacity = PillOpacity.Value / 100.0);
            ExpandedOpacity.PreviewMouseLeftButtonUp += (_, _) =>
                SaveIslandSettings(s => s.IslandExpandedOpacity = ExpandedOpacity.Value / 100.0);

            ApplyIslandAppearance();
        }

        /// <summary>Применяет цвет и прозрачность к таблетке: у свёрнутого
        /// и раскрытого состояния — свои настройки. Параметры-переопределения —
        /// для живого применения во время движения ползунка, до сохранения.</summary>
        private void ApplyIslandAppearance(double? pillOpacity = null, double? expandedOpacity = null)
        {
            bool expanded = ExpandedPanel.Visibility == Visibility.Visible;
            var hex = expanded ? _settings.IslandExpandedColor : _settings.IslandPillColor;
            var opacity = Math.Clamp(
                expanded
                    ? expandedOpacity ?? _settings.IslandExpandedOpacity
                    : pillOpacity ?? _settings.IslandPillOpacity,
                0.3, 1.0);
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                Pill.Background = new SolidColorBrush(color) { Opacity = opacity };
            }
            catch { /* некорректный hex в конфиге — оставляем как есть */ }

            UpdateSwatchSelection(PillColors, _settings.IslandPillColor);
            UpdateSwatchSelection(ExpandedColors, _settings.IslandExpandedColor);
        }

        private void BuildSwatches(StackPanel host, bool isPill)
        {
            host.Children.Clear();
            foreach (var hex in AppearancePresets)
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var swatch = new Border
                {
                    Width = 20,
                    Height = 20,
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 6, 0),
                    Background = new SolidColorBrush(color),
                    BorderThickness = new Thickness(2),
                    Cursor = Cursors.Hand,
                    ToolTip = hex,
                    Tag = hex
                };
                swatch.MouseLeftButtonUp += (_, _) =>
                {
                    SaveIslandSettings(s =>
                    {
                        if (isPill) s.IslandPillColor = hex;
                        else s.IslandExpandedColor = hex;
                    });
                    ApplyIslandAppearance();
                };
                host.Children.Add(swatch);
            }
        }

        /// <summary>Белое кольцо вокруг выбранного цвета.</summary>
        private static void UpdateSwatchSelection(StackPanel host, string selectedHex)
        {
            foreach (var child in host.Children)
            {
                if (child is Border b && b.Tag is string hex)
                    b.BorderBrush = string.Equals(hex, selectedHex, StringComparison.OrdinalIgnoreCase)
                        ? Brushes.White
                        : new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
            }
        }

        // Во время движения — только живое применение; сохранение — на MouseUp выше
        private void PillOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_appearanceInit) return;
            ApplyIslandAppearance(pillOpacity: e.NewValue / 100.0);
            SaveIslandSettings(s => s.IslandPillOpacity = e.NewValue / 100.0);
            if (!IsLoaded) return; 
            ApplyIslandAppearance();
        }

        private void ExpandedOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_appearanceInit) return;
            ApplyIslandAppearance(expandedOpacity: e.NewValue / 100.0);
        }

        // ---------------- Калькулятор ----------------

        private void OpenCalculator_Click(object sender, RoutedEventArgs e)
        {
            if (_calc == null)
            {
                _calc = new CalculatorWindow();
                _calc.Closed += (_, _) => _calc = null;
                _calc.Show();
            }
            else
            {
                _calc.Activate();
            }
        }
    }
}
