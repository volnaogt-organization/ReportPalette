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
    /// </summary>
    public partial class IslandWindow
    {
        /// <summary>Пресеты цвета фона (тёмные — текст на острове белый).</summary>
        private static readonly string[] AppearancePresets =
        {
            "#252525", "#101010", "#1E3A5F", "#2D1B4E", "#1B4332", "#4A2020", "#3A3A3A"
        };

        // Пока true, обработчики слайдеров не сохраняют значения (идёт инициализация)
        private bool _appearanceInit;

        private CalculatorWindow? _calc;

        /// <summary>Вызывается из конструктора: собрать свотчи и выставить слайдеры.</summary>
        private void InitAppearance()
        {
            BuildSwatches(PillColors, isPill: true);
            BuildSwatches(ExpandedColors, isPill: false);

            _appearanceInit = true;
            var s = SettingsService.Load();
            PillOpacity.Value = Math.Clamp(s.IslandPillOpacity, 0.3, 1.0) * 100;
            ExpandedOpacity.Value = Math.Clamp(s.IslandExpandedOpacity, 0.3, 1.0) * 100;
            _appearanceInit = false;

            ApplyIslandAppearance();
        }

        /// <summary>Применяет цвет и прозрачность к таблетке: у свёрнутого
        /// и раскрытого состояния — свои настройки.</summary>
        private void ApplyIslandAppearance()
        {
            var s = SettingsService.Load();
            bool expanded = ExpandedPanel.Visibility == Visibility.Visible;
            var hex = expanded ? s.IslandExpandedColor : s.IslandPillColor;
            var opacity = Math.Clamp(
                expanded ? s.IslandExpandedOpacity : s.IslandPillOpacity, 0.3, 1.0);
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                Pill.Background = new SolidColorBrush(color) { Opacity = opacity };
            }
            catch { /* некорректный hex в конфиге — оставляем как есть */ }

            UpdateSwatchSelection(PillColors, s.IslandPillColor);
            UpdateSwatchSelection(ExpandedColors, s.IslandExpandedColor);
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

        private void PillOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_appearanceInit) return;
            SaveIslandSettings(s => s.IslandPillOpacity = e.NewValue / 100.0);
            if (!IsLoaded) return; 
            ApplyIslandAppearance();
        }

        private void ExpandedOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_appearanceInit) return;
            SaveIslandSettings(s => s.IslandExpandedOpacity = e.NewValue / 100.0);
            ApplyIslandAppearance();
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
