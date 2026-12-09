// VESA CVT reduced-blanking (v1) timing calculator.
using System;

namespace StretchRes
{
    public struct Timing
    {
        public int HTotal, HFrontPorch, HSync, VTotal, VFrontPorch, VSync;
        public long PixelClockKHz;
    }

    public static class Cvt
    {
        public static Timing ReducedBlanking(int w, int h, int hz)
        {
            const double MinVBlankUs = 460.0;
            const int HBlank = 160, HSync = 32, HFront = 48, VFront = 3, MinVBackPorch = 6;
            const double ClockStepMHz = 0.25;

            int hRnd = (w / 8) * 8;
            int vSync = VSyncForAspect(w, h);

            double hPeriodEst = ((1000000.0 / hz) - MinVBlankUs) / h;
            int vbi = (int)Math.Floor(MinVBlankUs / hPeriodEst) + 1;
            int minVbi = VFront + vSync + MinVBackPorch;
            if (vbi < minVbi) vbi = minVbi;

            var t = new Timing();
            t.VTotal = h + vbi;
            t.HTotal = hRnd + HBlank;
            t.HFrontPorch = HFront;
            t.HSync = HSync;
            t.VFrontPorch = VFront;
            t.VSync = vSync;
            double mhz = ClockStepMHz * Math.Floor((hz * (double)t.VTotal * t.HTotal / 1000000.0) / ClockStepMHz);
            t.PixelClockKHz = (long)Math.Round(mhz * 1000);
            return t;
        }

        static int VSyncForAspect(int w, int h)
        {
            if (h * 4 / 3 == w) return 4;
            if (h * 16 / 9 == w) return 5;
            if (h * 16 / 10 == w) return 6;
            if (h * 5 / 4 == w || h * 15 / 9 == w) return 7;
            return 10;
        }
    }
}
