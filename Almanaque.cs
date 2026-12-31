using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Categorías del almanaque: pestaña propia "Paraplantas" y las variantes dentro de las
    /// categorías del juego donde sale la Paraplanta Esmeralda. (En la de dinero, 金咖啡豆,
    /// ya entran por Money.IsGoldPlant, en Paraplantas.cs.)
    static class Almanaque
    {
        const string Boton = "LookParaplantas";

        [HarmonyPatch(typeof(AlmanacPlantMenu), nameof(AlmanacPlantMenu.Awake))]
        static class PonerPestana
        {
            [HarmonyPostfix]
            static void Post(AlmanacPlantMenu __instance)
            {
                try { Crear(__instance); }
                catch (Exception e) { MelonLogger.Error("Pestaña Paraplantas: " + e); }
            }
        }

        /// La Esmeralda, sus variantes y la Rubí (Esmeralda con Melonpulta), que ya trae el juego.
        static bool EnPestana(PlantType t) => t == Paraplantas.Base || t == PlantType.RedEmeraldUmbrella || Paraplantas.Es(t);

        static void Crear(AlmanacPlantMenu menu)
        {
            var lista = menu.transform.Find("Scroll View/Viewport/Content");
            var molde = lista ? lista.Find("LookRedCard") : null;
            if (!molde || lista.Find(Boton)) return;
            var b = Object.Instantiate(molde.gameObject, lista);
            b.name = Boton;
            foreach (var t in b.GetComponentsInChildren<TextMeshProUGUI>(true)) t.text = "Paraplantas";
            var ev = new UnityEvent();
            ev.AddListener((Action)(() => menu.ShowPlants((Func<PlantType, bool>)(EnPestana))));
            b.GetComponent<UIButton>().clickEvent = ev;
            // La lista se coloca sola según el orden: justo debajo de "desbloqueadas" (已解锁).
            var antes = lista.Find("LookUnlocked");
            if (antes) b.transform.SetSiblingIndex(antes.GetSiblingIndex() + 1);
        }

        // Filtros de 究极植物 (definitivas) y 旅行弱究 / 旅行强究 (definitivas de Viaje): cada variante
        // responde lo mismo que la Esmeralda.
        [HarmonyPatch(typeof(AlmanacPlantMenu.__c), nameof(AlmanacPlantMenu.__c._LookUlti_b__30_0))]
        static class Definitivas
        {
            [HarmonyPostfix]
            static void Post(AlmanacPlantMenu.__c __instance, PlantType __0, ref bool __result)
            { if (Paraplantas.Es(__0)) __result = __instance._LookUlti_b__30_0(Paraplantas.Base); }
        }

        // Desde la 4.3 estas dos páginas filtran cartas (cardFilter), no tipos de planta.
        [HarmonyPatch(typeof(AlmanacPlantMenu), nameof(AlmanacPlantMenu.LookTravelUlti))]
        static class DefinitivasDeViaje
        {
            [HarmonyPostfix]
            static void Post(AlmanacPlantMenu __instance)
            {
                var original = __instance.cardFilter;
                if (original == null) return;
                AlmanacCardUI esmeralda = null;
                foreach (var c in __instance.GetComponentsInChildren<AlmanacCardUI>(true)) if (c.PlantType == Paraplantas.Base && original.Invoke(c)) { esmeralda = c; break; }
                if (!esmeralda) return;
                __instance.cardFilter = (Func<AlmanacCardUI, bool>)(c => Paraplantas.Es(c.PlantType) || original.Invoke(c));
                __instance.ApplySearch();
            }
        }
    }
}
