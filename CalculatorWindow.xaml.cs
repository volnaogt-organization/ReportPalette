using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HotkeyApp
{
    /// <summary>
    /// Отдельное окно калькулятора в стиле острова. Тащится за шапку,
    /// 📌 закрепляет поверх окон (как режим «поверх всех окон» у палитры),
    /// позиция и закрепление запоминаются. Парсер выражений — свой
    /// (рекурсивный спуск: + − × ÷, скобки, %, унарный минус), без
    /// сторонних зависимостей и без DataTable.Compute.
    /// </summary>
    public partial class CalculatorWindow : Window
    {
        private string _expr = "";
        private bool _justEvaluated;

        private static readonly string[,] Keys =
        {
            { "C", "⌫", "%", "÷" },
            { "7", "8", "9", "×" },
            { "4", "5", "6", "−" },
            { "1", "2", "3", "+" },
            { "±", "0", ",", "=" },
        };

        public CalculatorWindow()
        {
            InitializeComponent();
            BuildKeys();
            RestorePlacement();
        }

        // ---------------- Размещение и закрепление ----------------

        private void RestorePlacement()
        {
            var s = SettingsService.Load();
            if (s.CalcLeft.HasValue && s.CalcTop.HasValue)
            {
                Left = s.CalcLeft.Value;
                Top = s.CalcTop.Value;
                WindowStartupLocation = WindowStartupLocation.Manual;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            Topmost = s.CalcTopmost;
            UpdatePinVisual();
        }

        protected override void OnClosed(EventArgs e)
        {
            var s = SettingsService.Load();
            s.CalcLeft = Left;
            s.CalcTop = Top;
            s.CalcTopmost = Topmost;
            try { SettingsService.Save(s); } catch { }
            base.OnClosed(e);
        }

        private void UpdatePinVisual()
            => PinButton.Opacity = Topmost ? 1.0 : 0.45;

        private void PinButton_Click(object sender, RoutedEventArgs e)
        {
            Topmost = !Topmost;
            UpdatePinVisual();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                try { DragMove(); } catch { }
        }

        // ---------------- Клавиши ----------------

        private void BuildKeys()
        {
            var style = (Style)FindResource("CalcKey");
            for (int r = 0; r < Keys.GetLength(0); r++)
            for (int c = 0; c < Keys.GetLength(1); c++)
            {
                var key = Keys[r, c];
                var btn = new Button
                {
                    Content = key,
                    Style = style,
                    Tag = key == "=" ? "Accent" : null
                };
                var captured = key;
                btn.Click += (_, _) => Press(captured);
                KeysGrid.Children.Add(btn);
            }
        }

        private void Press(string key)
        {
            switch (key)
            {
                case "C":
                    _expr = "";
                    _justEvaluated = false;
                    break;
                case "⌫":
                    if (_justEvaluated) { _justEvaluated = false; break; }
                    if (_expr.Length > 0) _expr = _expr[..^1];
                    break;
                case "=":
                    EvaluateAndShow();
                    break;
                case "+" or "−" or "×" or "÷":
                    _justEvaluated = false;
                    if (_expr.Length == 0)
                    {
                        if (key == "−") _expr = "-"; // унарный минус в начале
                        break;
                    }
                    if (IsOperator(_expr[^1]))
                        _expr = _expr[..^1] + key; // заменяем прошлый оператор
                    else
                        _expr += key;
                    break;
                case "%":
                    _justEvaluated = false;
                    if (_expr.Length > 0 && (char.IsDigit(_expr[^1]) || _expr[^1] == ')'))
                        _expr += "%";
                    break;
                case ",":
                    _justEvaluated = false;
                    // одна запятая на число
                    int i = _expr.Length - 1;
                    while (i >= 0 && (char.IsDigit(_expr[i]) || _expr[i] == ',')) i--;
                    var lastNumber = _expr[(i + 1)..];
                    if (!lastNumber.Contains(','))
                        _expr += _expr.Length == 0 || IsOperator(_expr[^1]) ? "0," : ",";
                    break;
                case "±":
                    ToggleSign();
                    break;
                default: // цифры
                    if (_justEvaluated) { _expr = ""; _justEvaluated = false; }
                    _expr += key;
                    break;
            }
            RefreshDisplay();
        }

        private static bool IsOperator(char ch) => ch is '+' or '−' or '×' or '÷';

        private static bool IsPlainNumber(string s)
        {
            foreach (var ch in s)
                if (!char.IsDigit(ch) && ch != ',' && ch != '%') return false;
            return s.Length > 0;
        }

        /// <summary>± : меняет знак последнего числа; повторное нажатие снимает.</summary>
        private void ToggleSign()
        {
            if (_expr.Length == 0) return;

            // снять знак: хвост вида "(-n)"
            if (_expr.EndsWith(")"))
            {
                int open = _expr.LastIndexOf("(-", StringComparison.Ordinal);
                if (open >= 0 && IsPlainNumber(_expr[(open + 2)..^1]))
                {
                    _expr = _expr[..open] + _expr[(open + 2)..^1];
                    _justEvaluated = false;
                    return;
                }
            }

            int i = _expr.Length - 1;
            while (i >= 0 && (char.IsDigit(_expr[i]) || _expr[i] == ',' || _expr[i] == '%')) i--;
            var number = _expr[(i + 1)..];
            if (number.Length == 0) return;
            _expr = _expr[..(i + 1)] + "(-" + number + ")";
            _justEvaluated = false;
        }

        private void EvaluateAndShow()
        {
            if (_expr.Length == 0) return;
            try
            {
                var result = Evaluate(_expr);
                if (double.IsNaN(result) || double.IsInfinity(result))
                    throw new FormatException();
                ExprText.Text = _expr + " =";
                _expr = result.ToString("0.########", CultureInfo.InvariantCulture)
                              .Replace('.', ',');
                _justEvaluated = true;
            }
            catch
            {
                ExprText.Text = "";
                _expr = "";
                _justEvaluated = false;
                ResultText.Text = "Ошибка";
                return;
            }
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (!_justEvaluated)
                ExprText.Text = "";
            ResultText.Text = _expr.Length == 0 ? "0" : _expr;
        }

        // ---------------- Парсер выражений ----------------

        /// <summary>Рекурсивный спуск: + − × ÷, скобки, постфиксный %, унарный минус.</summary>
        private static double Evaluate(string expr)
        {
            var s = expr.Replace('−', '-').Replace('×', '*').Replace('÷', '/')
                        .Replace(',', '.');
            int pos = 0;

            double ParseExpr()
            {
                var v = ParseTerm();
                while (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
                {
                    var op = s[pos++];
                    var r = ParseTerm();
                    v = op == '+' ? v + r : v - r;
                }
                return v;
            }

            double ParseTerm()
            {
                var v = ParseFactor();
                while (pos < s.Length && (s[pos] == '*' || s[pos] == '/'))
                {
                    var op = s[pos++];
                    var r = ParseFactor();
                    v = op == '*' ? v * r : v / r;
                }
                return v;
            }

            double ParseFactor()
            {
                if (pos >= s.Length) throw new FormatException();
                double v;
                if (s[pos] == '-') { pos++; v = -ParseFactor(); }
                else if (s[pos] == '+') { pos++; v = ParseFactor(); }
                else if (s[pos] == '(')
                {
                    pos++;
                    v = ParseExpr();
                    if (pos >= s.Length || s[pos] != ')') throw new FormatException();
                    pos++;
                }
                else
                {
                    int start = pos;
                    while (pos < s.Length && (char.IsDigit(s[pos]) || s[pos] == '.')) pos++;
                    if (start == pos ||
                        !double.TryParse(s[start..pos], NumberStyles.Any,
                                         CultureInfo.InvariantCulture, out v))
                        throw new FormatException();
                }
                while (pos < s.Length && s[pos] == '%') { v /= 100.0; pos++; }
                return v;
            }

            var result = ParseExpr();
            if (pos != s.Length) throw new FormatException();
            return result;
        }

        // ---------------- Ввод с клавиатуры ----------------

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            string? key = e.Key switch
            {
                >= Key.D0 and <= Key.D9 => ((char)('0' + (e.Key - Key.D0))).ToString(),
                >= Key.NumPad0 and <= Key.NumPad9 => ((char)('0' + (e.Key - Key.NumPad0))).ToString(),
                Key.Add or Key.OemPlus => "+",
                Key.Subtract or Key.OemMinus => "−",
                Key.Multiply => "×",
                Key.Divide or Key.OemQuestion => "÷",
                Key.OemComma or Key.Decimal or Key.OemPeriod => ",",
                Key.Enter => "=",
                Key.Back => "⌫",
                Key.Escape => "C",
                _ => null
            };
            if (key != null)
            {
                Press(key);
                e.Handled = true;
            }
        }
    }
}
