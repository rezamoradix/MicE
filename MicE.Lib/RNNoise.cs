using System.Runtime.InteropServices;

namespace MicE.Lib;

// P/Invoke into rnnoise.dll (64-bit, built from https://github.com/xiph/rnnoise)
internal static class RNNoise
{
    [DllImport("rnnoise", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr rnnoise_create(IntPtr model);

    [DllImport("rnnoise", CallingConvention = CallingConvention.Cdecl)]
    public static extern float rnnoise_process_frame(IntPtr st, [Out] float[] output, [In] float[] input);

    [DllImport("rnnoise", CallingConvention = CallingConvention.Cdecl)]
    public static extern void rnnoise_destroy(IntPtr st);
}
