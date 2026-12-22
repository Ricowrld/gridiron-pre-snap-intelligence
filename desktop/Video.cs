using System;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gridiron
{
    public sealed class Frame
    {
        public readonly int W, H;
        public readonly byte[] Pixels;

        public Frame(int width, int height)
        {
            W = width; H = height;
            Pixels = new byte[checked(W * H * 4)];
        }
        public BitmapSource Image()
        {
            return BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, Pixels, W * 4);
        }
    }

    interface IFilm : IDisposable
    {
        int Count { get; }
        double Fps { get; }
        Frame Read(int frame);
    }

    // Minimal COM declarations, in native vtable order. Unused slots are never called.
    [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAttributes
    {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        void GetUINT32(ref Guid key, out int value);
        void GetUINT64(ref Guid key, out long value);
        void GetDouble(); void GetGUID(); void GetStringLength(); void GetString();
        void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob();
        void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
        void SetUINT32(ref Guid key, int value);
        void SetUINT64(); void SetDouble();
        void SetGUID(ref Guid key, ref Guid value);
    }

    [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IReader
    {
        void GetStreamSelection();
        void SetStreamSelection(int stream, bool selected);
        void GetNativeMediaType();
        void GetCurrentMediaType(int stream, [MarshalAs(UnmanagedType.IUnknown)] out object media);
        void SetCurrentMediaType(int stream, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] object media);
        void SetCurrentPosition(ref Guid format, ref Variant pos);
        void ReadSample(int stream, int flags, out int actual, out int status, out long time, out ISample sample);
        void Flush(); void GetServiceForStream();
        void GetPresentationAttribute(int stream, ref Guid key, out Variant value);
    }

    [StructLayout(LayoutKind.Explicit, Size=24)]
    struct Variant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public long Value;
    }

    [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISample
    {
        // IMFAttributes
        void A0(); void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9();
        void B0(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9();
        void C0(); void C1(); void C2(); void C3(); void C4(); void C5(); void C6(); void C7(); void C8(); void C9();
        void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime(); void SetSampleTime();
        void GetSampleDuration(); void SetSampleDuration(); void GetBufferCount(); void GetBufferByIndex();
        void ConvertToContiguousBuffer(out IMediaBuffer buffer);
    }

    [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMediaBuffer
    {
        void Lock(out IntPtr data, out int size, out int length);
        void Unlock();
    }

    // Read actual decoded frames for tagging and short, bidirectional tracking runs.
    // The analysis clock uses nominal FPS, including on variable-rate recordings.
    sealed class Video : IFilm
    {
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFCreateAttributes(out IAttributes attrs, int capacity);
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFCreateMediaType([MarshalAs(UnmanagedType.IUnknown)] out object media);
        [DllImport("mfreadwrite.dll", CharSet=CharSet.Unicode, ExactSpelling=true, PreserveSig=false)]
        static extern void MFCreateSourceReaderFromURL(string url, IAttributes attrs, out IReader reader);

        const int FirstVideo = -4;
        IReader reader;
        bool started;
        int width, height, stride, last = -1;
        Frame previous;
        public int Count { get; private set; }
        public double Fps { get; private set; }

        public Video(string path)
        {
            IAttributes attrs = null;
            object wanted = null, actual = null;
            try
            {
                MFStartup(0x20070, 0);
                started = true;
                MFCreateAttributes(out attrs, 1);
                Guid process = new Guid("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d");
                attrs.SetUINT32(ref process, 1);
                MFCreateSourceReaderFromURL(path, attrs, out reader);
                reader.SetStreamSelection(-2, false);
                reader.SetStreamSelection(FirstVideo, true);
                MFCreateMediaType(out wanted);
                Guid major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
                Guid video = new Guid("73646976-0000-0010-8000-00aa00389b71");
                Guid sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
                Guid rgb = new Guid("00000016-0000-0010-8000-00aa00389b71");
                ((IAttributes)wanted).SetGUID(ref major, ref video);
                ((IAttributes)wanted).SetGUID(ref sub, ref rgb);
                reader.SetCurrentMediaType(FirstVideo, IntPtr.Zero, wanted);
                reader.GetCurrentMediaType(FirstVideo, out actual);
                var a = (IAttributes)actual;
                Guid size = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
                Guid rate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
                Guid pitch = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
                Guid duration = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
                long dim, fps;
                a.GetUINT64(ref size, out dim);
                width = (int)(dim >> 32); height = (int)dim;
                if (width < 1 || height < 1 || (long)width * height > 33554432)
                    throw new InvalidOperationException("Unsupported film dimensions.");
                try { a.GetUINT32(ref pitch, out stride); }
                catch (COMException) { stride = -4 * width; }
                a.GetUINT64(ref rate, out fps);
                Fps = (fps >> 32) / (double)(uint)fps;
                if (!(Fps >= 1 && Fps <= 300)) Fps = 30;
                Variant length;
                reader.GetPresentationAttribute(-1, ref duration, out length);
                Count = Math.Max(1, checked((int)Math.Round(length.Value * Fps / 1e7)));
            }
            catch { Dispose(); throw; }
            finally { Release(attrs); Release(actual); Release(wanted); }
        }

        public Frame Read(int frame)
        {
            frame = Math.Min(Count - 1, Math.Max(0, frame));
            if (frame == last && previous != null) return previous;
            long target = (long)Math.Round(frame * 1e7 / Fps);
            if (frame < last || frame - last > 12)
            {
                var pos = new Variant { Type = 20, Value = target };
                Guid timeFormat = Guid.Empty;
                reader.SetCurrentPosition(ref timeFormat, ref pos);
            }
            for (int i = 0; i < 3000; i++)
            {
                int stream, flags;
                long stamp;
                ISample sample = null;
                try
                {
                    reader.ReadSample(FirstVideo, 0, out stream, out flags, out stamp, out sample);
                    if ((flags & 1) != 0) throw new InvalidOperationException("The video decoder stopped.");
                    if ((flags & 32) != 0) RefreshLayout();
                    if ((flags & 2) != 0) break;
                    if (sample == null || stamp < target - 0.49 * 1e7 / Fps) continue;
                    previous = Copy(sample);
                    last = frame;
                    return previous;
                }
                finally { Release(sample); }
            }
            if (previous != null && last == frame - 1 && frame == Count - 1) return previous;
            throw new InvalidOperationException("Could not decode this frame. Try a constant-rate H.264 MP4.");
        }

        void RefreshLayout()
        {
            object media;
            reader.GetCurrentMediaType(FirstVideo, out media);
            try
            {
                var a = (IAttributes)media;
                var size = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
                var pitch = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
                long dim;
                a.GetUINT64(ref size, out dim);
                if (width != (int)(dim >> 32) || height != (int)dim)
                    throw new InvalidOperationException("Frame dimensions changed mid-clip.");
                try { a.GetUINT32(ref pitch, out stride); }
                catch (COMException) { stride = -4 * width; }
            }
            finally { Release(media); }
        }

        Frame Copy(ISample sample)
        {
            IMediaBuffer buffer;
            sample.ConvertToContiguousBuffer(out buffer);
            try
            {
                IntPtr data;
                int capacity, length;
                buffer.Lock(out data, out capacity, out length);
                try
                {
                    int row = width * 4, step = Math.Abs(stride);
                    if (length < row * height || length > capacity) throw new InvalidOperationException("Short video frame.");
                    if (step < row || (long)step * height > length) step = row;
                    Frame result = new Frame(width, height);
                    if (stride == row) Marshal.Copy(data, result.Pixels, 0, row * height);
                    else for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(data, (stride < 0 ? height - 1 - y : y) * step), result.Pixels, y * row, row);
                    return result;
                }
                finally { buffer.Unlock(); }
            }
            finally { Release(buffer); }
        }

        static void Release(object value) { if (value != null) Marshal.ReleaseComObject(value); }

        public void Dispose()
        {
            Release(reader); reader = null;
            if (started) MFShutdown();
            started = false;
        }
    }
}
