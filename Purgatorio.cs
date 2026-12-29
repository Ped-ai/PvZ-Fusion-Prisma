using System;
using Il2Cpp;

namespace PrismaPea
{
    /// Niveles de Purgatorio (炼狱) de Desafíos: 100 oleadas seguidas, sin rondas, y para el juego no son Viaje.
    static class Purgatorio
    {
        // Normal, aleatorio 1 a 3, misterioso, aleatorio "Destino" y el de la evolución de los dioses.
        static readonly int[] Niveles = { 105, 112, 120, 154, 169, 181, 194 };
        public static bool Es(LevelType modo, int nivel) => modo == LevelType.Challenge && Array.IndexOf(Niveles, nivel) >= 0;
    }
}
