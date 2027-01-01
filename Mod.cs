using System;
using CustomizeLib.MelonLoader;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(PrismaPea.Mod), "Lanzaguisantes Prisma", "1.21.0", "Ped-ai")]
[assembly: MelonPriority(100)] // después de CustomizeLib

namespace PrismaPea
{
    public class Mod : MelonMod
    {
        // ---------- Ajustes de la planta: cambia estos números y recompila ----------
        public const int Id = 7777;                 // el juego usa hasta 5010; Fusion+ usa 6001 en adelante
        public const int Dano = 40;                 // Lanzaguisantes normal: 20
        public const float SegundosEntreDisparos = 1.5f;
        public const int Vida = 300;
        public const float Recarga = 7.5f;
        public const int Coste = 200;
        public const int DisparosPorEstallido = 7;  // uno por cada color del arcoíris
        const string Nombre = "Lanzaguisantes Prisma";
        // -----------------------------------------------------------------------------

        public static readonly PlantType Tipo = (PlantType)Id;

        public override void OnInitializeMelon()
        {
            CustomCore.AddPlantAlmanacStrings(Tipo, Nombre,
                "Dispara guisantes de elementos al azar.\n\n" +
                $"<color=#3D1400>Ataque:</color> <color=red>{Dano} por guisante, uno cada {SegundosEntreDisparos.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} segundos</color>\n" +
                $"<color=#3D1400>Vida:</color> <color=red>{Vida}</color>\n" +
                "<color=#3D1400>Elementos:</color> <color=red>fuego, hielo, ajo y hierro</color>\n" +
                $"<color=#3D1400>Estallido prisma:</color> <color=red>cada {DisparosPorEstallido} disparos lanza los cuatro elementos en 3 filas</color>",
                "Un día se tragó un rayo de sol a través de una gota de lluvia y, desde entonces, no consigue decidirse por un solo color.",
                Coste);
            // Sin esto el juego la toma por planta definitiva y solo la permite en el modo Viaje.
            if (!CustomCore.CustomPlantTypes.Contains(Tipo)) CustomCore.CustomPlantTypes.Add(Tipo);
            Guardian.Iniciar(HarmonyInstance);
            Paraplantas.Iniciar(); ParaplantaPatapum.Iniciar();
            Coloso.Iniciar();
            GarrasFuego.Iniciar();
            // CustomizeLib la muestra sola en la pestaña de plantas de mods (二创植物) al elegir cartas.
        }

        public override void OnUpdate()
        {
            Guardian.Tick();
            Paraplantas.Tick(); ParaplantaPatapum.Tick();
            Coloso.Tick();
            BarraColoso.Tick();
            GarrasFuego.Tick();
            ModoArcoiris.Tick();
#if PRUEBA
            if (Environment.GetEnvironmentVariable("PRUEBA_PATAPUM") is string pp) { PruebaPatapum.Tick(pp); return; }
            if (Environment.GetEnvironmentVariable("PRUEBA_43") == "1") Prueba43.Tick(); else
            Prueba.Tick();
#endif
        }

        public override void OnLateUpdate() { ModoArcoiris.Colorear(); }
    }
}
