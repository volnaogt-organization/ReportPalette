using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HotkeyApp
{
    /// <summary>
    /// Вкладка «Календарь» острова: сетка месяца (неделя с понедельника,
    /// сегодня подсвечено) и напоминания простыми словами —
    /// «завтра 9:00 созвон», «18:30 забрать заказ», «12.12 10:00 отчёт».
    /// Напоминания хранятся в настройках; когда время приходит, остров
    /// раскрывается с текстом напоминания, а запись снимается.
    /// </summary>
    public partial class IslandWindow
    {
        private DateTime _calMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime _calSelected = DateTime.Today;

        private static readonly CultureInfo Ru = new("ru-RU");

        private void PrevMonth_Click(object sender, RoutedEventArgs e)
        {
            _calMonth = _calMonth.AddMonths(-1);
            BuildCalendar();
        }

        private void NextMonth_Click(object sender, RoutedEventArgs e)
        {
            _calMonth = _calMonth.AddMonths(1);
            BuildCalendar();
        }

        /// <summary>Перестраивает сетку месяца и список напоминаний выбранного дня.</summary>
        private void BuildCalendar()
        {
            var monthName = _calMonth.ToString("MMMM yyyy", Ru);
            CalMonthTitle.Text = char.ToUpper(monthName[0]) + monthName.Substring(1);

            CalGrid.Children.Clear();
            foreach (var d in new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" })
                CalGrid.Children.Add(new TextBlock
                {
                    Text = d,
                    Foreground = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
                    FontSize = 10,
                    Height = 18,
                    TextAlignment = TextAlignment.Center
                });

            var reminders = SettingsService.Load().IslandReminders;

            // пустые ячейки перед первым числом (неделя начинается с понедельника)
            int offset = ((int)_calMonth.DayOfWeek + 6) % 7;
            for (int i = 0; i < offset; i++)
                CalGrid.Children.Add(new Border { Height = 30 });

            int days = DateTime.DaysInMonth(_calMonth.Year, _calMonth.Month);
            for (int day = 1; day <= days; day++)
            {
                var date = new DateTime(_calMonth.Year, _calMonth.Month, day);
                bool isToday = date == DateTime.Today;
                bool isSelected = date == _calSelected;
                bool hasReminder = reminders.Any(r => r.At.Date == date);

                var cell = new Border
                {
                    Height = 30,
                    Margin = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Cursor = Cursors.Hand,
                    Background = isToday
                        ? new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32))
                        : Brushes.Transparent,
                    BorderThickness = new Thickness(isSelected && !isToday ? 1 : 0),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0x6A, 0xFF, 0xFF, 0xFF)),
                    Child = new TextBlock
                    {
                        Text = hasReminder ? day + " •" : day.ToString(),
                        Foreground = Brushes.White,
                        FontSize = 12,
                        FontWeight = hasReminder ? FontWeights.SemiBold : FontWeights.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    ToolTip = hasReminder ? "Есть напоминание" : null
                };
                var captured = date;
                cell.MouseLeftButtonUp += (_, _) =>
                {
                    _calSelected = captured;
                    BuildCalendar();
                };
                CalGrid.Children.Add(cell);
            }

            BuildReminderList();
        }

        /// <summary>Напоминания выбранного дня: «HH:mm текст ✕».</summary>
        private void BuildReminderList()
        {
            ReminderDayTitle.Text = _calSelected == DateTime.Today
                ? "Сегодня"
                : _calSelected.ToString("d MMMM, ddd", Ru);

            ReminderList.Children.Clear();
            var reminders = SettingsService.Load().IslandReminders
                .Where(r => r.At.Date == _calSelected)
                .OrderBy(r => r.At)
                .ToList();

            if (reminders.Count == 0)
            {
                ReminderList.Children.Add(new TextBlock
                {
                    Text = "Напоминаний нет",
                    Foreground = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
                    FontSize = 11,
                    Margin = new Thickness(2, 0, 0, 0)
                });
                return;
            }

            foreach (var r in reminders)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
                var del = new Button
                {
                    Content = "✕",
                    FontSize = 9,
                    Padding = new Thickness(4, 0, 4, 0),
                    ToolTip = "Удалить"
                };
                DockPanel.SetDock(del, Dock.Right);
                var captured = r;
                del.Click += (_, _) =>
                {
                    SaveIslandSettings(s => s.IslandReminders.RemoveAll(
                        x => x.At == captured.At && x.Text == captured.Text));
                    BuildCalendar();
                };
                row.Children.Add(del);
                row.Children.Add(new TextBlock
                {
                    Text = $"{r.At:HH:mm}  {r.Text}",
                    Foreground = Brushes.White,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                ReminderList.Children.Add(row);
            }
        }

        private void AddReminder_Click(object sender, RoutedEventArgs e) => AddReminder();

        private void ReminderBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AddReminder();
            }
        }

        private void AddReminder()
        {
            var input = ReminderBox.Text.Trim();
            if (input.Length == 0) return;

            var at = ParseReminder(input, out var text);
            if (at == null)
            {
                ReminderDayTitle.Text = "Не понял время. Пример: «завтра 9:00 созвон»";
                return;
            }

            SaveIslandSettings(s => s.IslandReminders.Add(
                new IslandReminder { At = at.Value, Text = text }));
            ReminderBox.Text = "";
            _calMonth = new DateTime(at.Value.Year, at.Value.Month, 1);
            _calSelected = at.Value.Date;
            BuildCalendar();
        }

        /// <summary>
        /// Разбор «завтра 9:00 созвон», «18:30 забрать заказ», «12.12 10:00 отчёт».
        /// Время без даты, которое сегодня уже прошло, переносится на завтра.
        /// null — не разобрали.
        /// </summary>
        private static DateTime? ParseReminder(string input, out string text)
        {
            text = "";
            var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var date = DateTime.Today;
            bool dateGiven = false;
            int i = 0;

            if (i < parts.Length && parts[i].Equals("завтра", StringComparison.OrdinalIgnoreCase))
            { date = date.AddDays(1); dateGiven = true; i++; }
            else if (i < parts.Length && parts[i].Equals("послезавтра", StringComparison.OrdinalIgnoreCase))
            { date = date.AddDays(2); dateGiven = true; i++; }
            else if (i < parts.Length && DateTime.TryParseExact(parts[i],
                     new[] { "d.M", "dd.MM", "d.M.yyyy", "dd.MM.yyyy" },
                     Ru, DateTimeStyles.None, out var d))
            { date = d.Date; dateGiven = true; i++; }

            if (i >= parts.Length ||
                !TimeSpan.TryParseExact(parts[i],
                    new[] { @"h\:mm", @"hh\:mm" }, Ru, out var time))
                return null;
            i++;

            text = string.Join(' ', parts.Skip(i));
            var at = date + time;
            if (!dateGiven && at <= DateTime.Now)
                at = at.AddDays(1); // «18:30 …», а 18:30 сегодня уже прошло
            return at;
        }

        /// <summary>Раз в секунду (тик часов): если напоминание наступило —
        /// раскрыть остров с его текстом и снять запись.</summary>
        private void CheckReminders()
        {
            // Тик каждую секунду, но точность напоминаний — минута:
            // читаем настройки с диска только на нулевой секунде
            if (DateTime.Now.Second != 0) return;

            var now = DateTime.Now;
            var due = SettingsService.Load().IslandReminders
                .Where(r => r.At <= now)
                .OrderBy(r => r.At)
                .ToList();
            if (due.Count == 0) return;

            SaveIslandSettings(s => s.IslandReminders.RemoveAll(r => r.At <= now));

            TabTask.IsChecked = true;
            Expand("⏰ Напоминание:\n" +
                   string.Join("\n", due.Select(r => $"{r.At:HH:mm}  {r.Text}")));
            ScheduleCollapse(30); // даём прочитать, не сворачиваем сразу

            if (CalendarPage.Visibility == Visibility.Visible)
                BuildCalendar();
        }
    }
}
