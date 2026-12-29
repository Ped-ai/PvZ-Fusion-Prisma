using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;

namespace PrismaPea
{
    /// Qué zombis salen (distintos en cada partida) y cuánta vida tienen.
    static class Zombis
    {
        // ---------- Dificultad ----------
        public const float VidaInicio = 3f;  // multiplica la vida normal en la primera oleada...
        public const float VidaFinal = 6f;   // ...y sube poco a poco hasta esto en la última
        const int Faciles = 4, Medios = 4, Duros = 3; // cuántos tipos de cada grupo entran en la partida
        // --------------------------------

        static readonly ZombieType[] facil = { ZombieType.ConeZombie, ZombieType.PolevaulterZombie, ZombieType.BucketZombie, ZombieType.PaperZombie, ZombieType.DoorZombie, ZombieType.PeaShooterZombie, ZombieType.WallNutZombie };
        static readonly ZombieType[] medio = { ZombieType.FootballZombie, ZombieType.JackboxZombie, ZombieType.PogoZombie, ZombieType.LadderZombie, ZombieType.CherryShooterZombie, ZombieType.BucketNutZombie, ZombieType.IronPeaZombie, ZombieType.SquashZombie, ZombieType.JalapenoZombie, ZombieType.MinerZombie };
        static readonly ZombieType[] duro = { ZombieType.Gargantuar, ZombieType.BlackFootball, ZombieType.ElitePaperZombie, ZombieType.TallNutFootballZombie, ZombieType.IronPeaDoorZombie, ZombieType.CherryPaperZombie, ZombieType.GatlingFootballZombie, ZombieType.SuperPogoZombie, ZombieType.CatapultZombie };

        static readonly Random Azar = new Random();
        static List<ZombieType> partida = new List<ZombieType>();

        public static void Sortear()
        {
            partida = new List<ZombieType> { ZombieType.NormalZombie };
            foreach (var (grupo, n) in new[] { (facil, Faciles), (medio, Medios), (duro, Duros) })
                partida.AddRange(grupo.Where(z => GameAPP.resourcesManager.zombiePrefabs.ContainsKey(z)).OrderBy(_ => Azar.Next()).Take(n));
        }

        public static List<ZombieType> Lista() => partida;
        public static ZombieType Cualquiera() => partida[Azar.Next(partida.Count)];

        public static void SubirVida(Board b)
        {
            float t = b.theMaxWave > 0 ? Math.Min(1f, b.theWave / (float)b.theMaxWave) : 0;
            b.config.zombieHealthMultiplier = VidaInicio + (VidaFinal - VidaInicio) * t;
        }
    }
}
