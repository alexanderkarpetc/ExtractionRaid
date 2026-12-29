#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;

namespace View.UI.PauseMenu
{
    // Windows GPU Process Memory has one instance per process and physical adapter.
    internal sealed class WindowsGpuMemory : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Item
        {
            public IntPtr Name;
            public uint Status;
            public long Bytes;
        }

        [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(IntPtr source, IntPtr data, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr data, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format,
            ref uint size, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

        readonly string _prefix;
        IntPtr _query, _dedicated, _shared, _buffer;
        uint _capacity;

        public WindowsGpuMemory(int pid)
        {
            _prefix = $"pid_{pid}_";
            try
            {
                if (PdhOpenQueryW(IntPtr.Zero, IntPtr.Zero, out _query) != 0) return;
                PdhAddEnglishCounterW(_query, @"\GPU Process Memory(*)\Dedicated Usage", IntPtr.Zero, out _dedicated);
                PdhAddEnglishCounterW(_query, @"\GPU Process Memory(*)\Shared Usage", IntPtr.Zero, out _shared);
            }
            catch (DllNotFoundException) { _query = IntPtr.Zero; }
            catch (EntryPointNotFoundException) { Dispose(); }
        }

        public (long dedicated, long shared) Sample()
        {
            if (_query == IntPtr.Zero || PdhCollectQueryData(_query) != 0) return (-1, -1);
            return (Read(_dedicated), Read(_shared));
        }

        long Read(IntPtr counter)
        {
            if (counter == IntPtr.Zero) return -1;
            const uint large = 0x400, moreData = 0x800007D2;
            uint size = _capacity;
            uint result = PdhGetFormattedCounterArrayW(counter, large, ref size, out uint count, _buffer);
            if (result == moreData)
            {
                _capacity = size + 1024;
                _buffer = _buffer == IntPtr.Zero ? Marshal.AllocHGlobal((int)_capacity)
                    : Marshal.ReAllocHGlobal(_buffer, (IntPtr)_capacity);
                size = _capacity;
                result = PdhGetFormattedCounterArrayW(counter, large, ref size, out count, _buffer);
            }
            if (result != 0) return -1;
            long total = -1;
            int stride = Marshal.SizeOf<Item>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<Item>(_buffer + i * stride);
                if (item.Status > 1 || item.Name == IntPtr.Zero) continue;
                if (Marshal.PtrToStringUni(item.Name).StartsWith(_prefix, StringComparison.OrdinalIgnoreCase))
                    total = Math.Max(total, 0) + item.Bytes;
            }
            return total;
        }

        public void Dispose()
        {
            if (_query != IntPtr.Zero) PdhCloseQuery(_query);
            Marshal.FreeHGlobal(_buffer);
            _query = _buffer = IntPtr.Zero;
        }
    }
}
#endif
