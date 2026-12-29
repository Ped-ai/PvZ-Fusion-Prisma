using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

namespace PrismaPea
{
    /// Los zombis propios los saca el mod durante la partida, no la lista del juego. Aquí se apuntan en la lista
    /// de tipos del nivel para que se vean en la calle antes de empezar, solo si van a salir en esa ronda.
    [HarmonyPatch(typeof(InitZombieList), nameof(InitZombieList.InitZombie))]
    static class VistaPrevia
    {
        [HarmonyPostfix]
        static void Post(LevelType __0, int __1, int __3)
        {
            try
            {
                var tipos = InitZombieList.zombieTypeList;
                if (tipos == null) return;
                if (GarrasFuego.Toca(InitZombieList.theMaxWave, __0, __1)) tipos.Add(GarrasFuego.Tipo);
                if (InitZombieList.theMaxWave > 0 && Coloso.Toca(__3, __0, __1)) tipos.Add(Coloso.Tipo);
#if PRUEBA
                string l = ""; foreach (var t in tipos) l += (int)t + ",";
                string g = ""; foreach (var t in InitZombieList.zombieToSpawns) g += (int)t + ",";
                MelonLogger.Msg($"[PRUEBA] InitZombie {__0} nivel {__1} ronda {__3} tablero {(Board.Instance ? Board.Instance.theCurrentSurvivalRound : -1)} oleadas {InitZombieList.theMaxWave} tipos {l} sorteo {g}");
#endif
            }
            catch (Exception e) { MelonLogger.Error("Vista previa: " + e); }
        }
    }
}
