using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Crea la planta a partir del Lanzaguisantes del propio juego y la da de alta.
    static class Registro
    {
        static GameObject modelo, vista, muralla, murallaVista;

        static void CrearModelos(ResourcesManager rm)
        {
            if (modelo) return;
            // Padre inactivo: la copia no ejecuta Awake fuera de una partida.
            var almacen = new GameObject("PrismaPea_Modelos");
            almacen.SetActive(false);
            Object.DontDestroyOnLoad(almacen);

            var m = Object.Instantiate(rm.plantPrefabs[PlantType.Peashooter], almacen.transform);
            m.name = "PrismaPeaPrefab";
            m.tag = "Plant";
            m.GetComponent<Plant>().thePlantType = Mod.Tipo;
            Pintor.Arcoiris.Pintar(m);

            var v = Object.Instantiate(rm.plantPreviews[PlantType.Peashooter], almacen.transform);
            v.name = "PrismaPeaPreview";
            v.tag = "Preview";
            Pintor.Arcoiris.Pintar(v);
            muralla = Guardian.Modelo(rm, almacen.transform, false);
            murallaVista = Guardian.Modelo(rm, almacen.transform, true);
            Paraplantas.CrearModelos(rm, almacen.transform);
            ParaplantaPatapum.CrearModelos(rm, almacen.transform);
            Coloso.CrearModelo(rm, almacen.transform);
            GarrasFuego.CrearModelo(rm, almacen.transform);
            modelo = m;
            vista = v;
        }

        static void Datos()
        {
            Dato(Mod.Tipo, Mod.Dano, Mod.SegundosEntreDisparos, Mod.Vida, Mod.Recarga, Mod.Coste);
            Dato(Guardian.Tipo, 0, 0f, Guardian.Vida, Guardian.Recarga, Guardian.Coste);
            Dato(ParaplantaPatapum.Tipo, ParaplantaPatapum.Dano, 0f, ParaplantaPatapum.Vida, ParaplantaPatapum.Recarga, ParaplantaPatapum.Coste);
            // Las variantes heredan los números de la Paraplanta Esmeralda.
            var todas = PlantDataManager.PlantData_Default;
            if (todas != null && todas.ContainsKey(Paraplantas.Base))
            {
                var s = todas[Paraplantas.Base];
                foreach (var v in Paraplantas.Todas) Dato(v.Tipo, s.attackDamage, s.attackInterval, v.Vida > 0 ? v.Vida : s.maxHealth, s.cd, s.cost);
            }
        }

        static void Dato(PlantType t, int dano, float intervalo, int vida, float recarga, int coste)
        {
            var datos = PlantDataManager.PlantData_Default;
            if (datos != null && !datos.ContainsKey(t))
                datos.Add(t, new PlantDataManager.PlantData
                {
                    thePlantType = t, attackDamage = dano, attackInterval = intervalo, produceInterval = 0f, maxHealth = vida, cd = recarga, cost = coste
                });
            var abiertas = PlantDataManager.unlocked;
            if (abiertas != null && !abiertas.ContainsKey(t)) abiertas.Add(t, true);
        }

        [HarmonyPatch(typeof(GameAPP), nameof(GameAPP.LoadResources))]
        static class AlCargarRecursos
        {
            [HarmonyPostfix]
            static void Post()
            {
                try
                {
                    var rm = GameAPP.resourcesManager;
                    CrearModelos(rm);
                    rm.plantPrefabs[Mod.Tipo] = modelo;
                    rm.plantPreviews[Mod.Tipo] = vista;
                    rm.plantPrefabs[Guardian.Tipo] = muralla;
                    rm.plantPreviews[Guardian.Tipo] = murallaVista;
                    foreach (var v in Paraplantas.Todas) { rm.plantPrefabs[v.Tipo] = v.Modelo; rm.plantPreviews[v.Tipo] = v.Vista; if (!rm.allPlants.Contains(v.Tipo)) rm.allPlants.Add(v.Tipo); }
                    rm.plantPrefabs[ParaplantaPatapum.Tipo] = ParaplantaPatapum.Modelo;
                    rm.plantPreviews[ParaplantaPatapum.Tipo] = ParaplantaPatapum.Vista;
                    foreach (var t in new[] { Mod.Tipo, Guardian.Tipo, ParaplantaPatapum.Tipo }) if (!rm.allPlants.Contains(t)) rm.allPlants.Add(t);
                    Datos();
                    Coloso.Alta(rm);
                    GarrasFuego.Alta(rm);
                    ModoArcoiris.Registrar(vista.GetComponent<SpriteRenderer>().sprite);
                    MelonLogger.Msg("Lanzaguisantes Prisma registrada (ID " + Mod.Id + ")");
                }
                catch (Exception e) { MelonLogger.Error("No se pudo registrar la planta: " + e); }
            }
        }

        [HarmonyPatch(typeof(PlantDataManager), nameof(PlantDataManager.Init))]
        static class AlIniciarDatos { [HarmonyPostfix] static void Post() => Datos(); }

        [HarmonyPatch(typeof(PlantDataManager), nameof(PlantDataManager.UpdateUnlockStatus))]
        static class AlActualizarDesbloqueos { [HarmonyPostfix] static void Post() => Datos(); }
    }
}
