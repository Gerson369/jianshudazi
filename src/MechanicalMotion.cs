using System;

namespace Gerson.InputPet {
    struct MechanicalMotion {
        public double Antenna, Rock, Tune, Shutter;
        public bool Moving { get { return Antenna != 0 || Rock != 0 || Tune != 0 || Shutter != 0; } }

        static double Lobe(double time, double start, double span) {
            double t = (time - start) / span;
            if (t <= 0 || t >= 1) return 0;
            double s = Math.Sin(t * Math.PI);
            return s * s;
        }
        public static MechanicalMotion Gesture(BoxGesture kind, double t, int side, double strength) {
            var pose = new MechanicalMotion();
            switch (kind) {
                case BoxGesture.Glance:
                    pose.Tune = side * .28 * Lobe(t,.12,.76);
                    pose.Rock = side * .29 * Lobe(t,.2,.78); break;
                case BoxGesture.LookUp:
                    pose.Rock = -.74 * Lobe(t,.06,.8) + .16 * Lobe(t,.75,.25); break;
                case BoxGesture.RockHandle:
                    pose.Rock = .92 * Lobe(t,0,.46) - .48 * Lobe(t,.41,.37) + .16 * Lobe(t,.75,.25);
                    pose.Tune = side * .55 * Lobe(t,.07,.85); break;
                case BoxGesture.Stretch:
                case BoxGesture.Open:
                    pose.Antenna = BoxMotion.Smooth(t/.32) * (1 - BoxMotion.Smooth((t-.53)/.39));
                    pose.Rock = -.39 * Lobe(t,.08,.61) + .26 * Lobe(t,.64,.31);
                    pose.Tune = side * .64 * Lobe(t,.02,.65);
                    if (kind == BoxGesture.Open) pose.Shutter = Lobe(t,.64,.09);
                    break;
                case BoxGesture.Typing:
                    pose.Rock = .24 * Lobe(t,0,.44) - .12 * Lobe(t,.38,.48); break;
            }
            pose.Antenna *= strength; pose.Rock *= strength; pose.Tune *= strength;
            return pose;
        }
        public void Add(MechanicalMotion other, double weight) {
            Antenna += other.Antenna * weight; Rock += other.Rock * weight;
            Tune += other.Tune * weight; Shutter += other.Shutter * weight;
        }
        public MechanicalMotion WithInput(double dial, double press) {
            return new MechanicalMotion {
                Antenna = Math.Max(0, Math.Min(1, Antenna)), Rock = Math.Max(-1, Math.Min(1, Rock)),
                Tune = Math.Max(-1, Math.Min(1, Tune + dial)), Shutter = Math.Max(press, Math.Min(1, Shutter))
            };
        }
    }

    sealed class TuningDial {
        double from, target, began;
        public double At(double now) { return from + (target-from) * BoxMotion.Smooth((now-began)/150); }
        public void Turn(double steps, double now) {
            double next = Math.Max(-1, Math.Min(1, target + .31 * steps));
            if (target == next) return;
            from = At(now); target = next; began = now;
        }
        public bool Turning(double now) { return target != from && now >= began && now <= began + 150; }
        public void Reset() { from = target = began = 0; }
    }
}
