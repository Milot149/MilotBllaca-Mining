namespace MiningBelt.Core;

public static class Constants
{
    public const double G = 6.67430e-11;
    public const double SunMass = 1.989e30;
    public const double StarMass = 8.98266512e-2 * SunMass;
    public const double MuTrappist = G * StarMass;
    public const double Day2Sec = 86400.0;
    public const double DvPerFuel = 10000.0;
    public const double TimeToMineFully = 30.0;
    public const double MissionDays = 1827.0;
    public const double MaxStay = 60.0;
    public const double MinStay = 1.0;
    public const double MinTof = 0.1;
    public const int NAsteroids = 10000;
}
