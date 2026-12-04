using System;
using System.Runtime.InteropServices;

namespace HotkeyApp
{
    /// <summary>
    /// Вкладка «Система» острова: загрузка ЦП, память, диск C:.
    /// Без NuGet-зависимостей: GetSystemTimes / GlobalMemoryStatusEx напрямую
    /// из kernel32. Сэмпл ЦП снимается на каждом тике часов (раз в секунду),
    /// UI обновляется, только когда вкладка видна.
    /// </summary>
    public partial class IslandWindow
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad; // % занятой памяти
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(
            out System.Runtime.InteropServices.ComTypes.FILETIME lpIdleTime,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpKernelTime,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpUserTime);

        // Предыдущий сэмпл таймеров простоя/ядра/пользователя — ЦП считается по дельтам
        private ulong _prevIdle, _prevKernel, _prevUser;
        private bool _cpuPrimed;
        private double _cpuPercent;

        private static ulong ToU64(System.Runtime.InteropServices.ComTypes.FILETIME ft)
            => ((ulong)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

        /// <summary>Снимает сэмпл таймеров ЦП. Вызывается на каждом тике часов.</summary>
        private void SampleSystem()
        {
            try
            {
                if (!GetSystemTimes(out var idle, out var kernel, out var user)) return;
                ulong i = ToU64(idle), k = ToU64(kernel), u = ToU64(user);
                if (_cpuPrimed)
                {
                    ulong di = i - _prevIdle, dk = k - _prevKernel, du = u - _prevUser;
                    ulong total = dk + du; // время ядра уже включает простой
                    _cpuPercent = total == 0 ? 0 : (double)(total - di) / total * 100.0;
                }
                _prevIdle = i; _prevKernel = k; _prevUser = u;
                _cpuPrimed = true;
            }
            catch { }
        }

        /// <summary>Обновляет плитки вкладки «Система» (только когда она видна).</summary>
        private void UpdateSystemPage()
        {
            try
            {
                CpuText.Text = $"{_cpuPercent:0} %";
                CpuBar.ScaleX = Math.Clamp(_cpuPercent / 100.0, 0, 1);

                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
                if (GlobalMemoryStatusEx(ref mem))
                {
                    double totalGb = mem.ullTotalPhys / 1073741824.0;
                    double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
                    MemText.Text = $"{mem.dwMemoryLoad} %";
                    MemBar.ScaleX = Math.Clamp(mem.dwMemoryLoad / 100.0, 0, 1);
                    MemSub.Text = $"{usedGb:0.0} из {totalGb:0} ГБ";
                }

                var drive = new System.IO.DriveInfo("C");
                if (drive.IsReady)
                {
                    double freeGb = drive.AvailableFreeSpace / 1073741824.0;
                    double totalGb = drive.TotalSize / 1073741824.0;
                    DiskText.Text = $"{freeGb:0} ГБ";
                    DiskBar.ScaleX = Math.Clamp(1 - freeGb / totalGb, 0, 1);
                    DiskSub.Text = $"свободно из {totalGb:0} ГБ";
                }
            }
            catch { }
        }
    }
}
