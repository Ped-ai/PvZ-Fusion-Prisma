using System;
using System.Diagnostics;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace PrismaPea
{
    /// En el Modo Arcoíris solo se pueden elegir plantas arcoíris: las que tienen habilidad propia.
    static class Cartas
    {
        const string Pagina = "CartasArcoiris";
        static int biblioteca, vuelta;
        static Transform pagina;

        static bool pendiente;

        public static void Tick()
        {
            bool eligiendo = GameAPP.theGameStatus == GameStatus.Selecting;
            if (eligiendo) Preparar();
            vuelta = (vuelta + 1) % 10;
            if ((vuelta != 0 && !pendiente) || !InGameUI.Instance) return;
            var reloj = Stopwatch.StartNew();
            bool todo = true;
            if (InGameUI.Instance.SeedBank) todo &= Pintar(InGameUI.Instance.SeedBank, reloj);
            if (pagina && pagina.gameObject.activeInHierarchy)
            {
                // Las demás páginas quedan siempre ocultas.
                var c = pagina.parent;
                for (int i = 0; i < c.childCount; i++) { var h = c.GetChild(i); if (h != pagina && h.gameObject.activeSelf) h.gameObject.SetActive(false); }
                todo &= Pintar(pagina.gameObject, reloj);
            }
            // Los zombis de muestra que esperan a la derecha no están en la lista del tablero.
            if (eligiendo)
                foreach (var z in GameObject.FindGameObjectsWithTag("Zombie")) todo &= Pintor.Gris.Pintar(z, reloj);
            pendiente = !todo; // si no dio tiempo, sigue en el próximo cuadro
        }

        static void Preparar()
        {
            var lib = SeedLibrary.Instance;
            if (!lib || !lib.cardPagesContainer || lib.GetInstanceID() == biblioteca) return;
            biblioteca = lib.GetInstanceID();
            try
            {
                pagina = lib.CreateCardContainer(Pagina);
                var hoja = lib.CreateCardPage(pagina);
                hoja.gameObject.SetActive(true);
                foreach (var t in Habilidades.Elegibles()) Ajustar(lib.CreateCard(t, hoja), t);
                pagina.gameObject.SetActive(true);

                // Fuera los botones que llevan a otras plantas y a mazos guardados.
                var ui = InGameUI.Instance;
                foreach (var g in new Component[] { ui.showCardLayout, ui.selectCardGroupLayout, lib.lastPage, lib.nextPage })
                    if (g) g.gameObject.SetActive(false);
                var titulo = lib.transform.parent.Find("Title/Text");
                if (titulo) titulo.GetComponent<Il2CppTMPro.TextMeshProUGUI>().text = "Elige tus plantas arcoiris";
            }
            catch (Exception e) { MelonLogger.Error("No se pudo preparar la página de cartas: " + e); }
        }

        // CreateCard deja coste y recarga genéricos. El recargo de las setas de día lo suma el juego después.
        static void Ajustar(CardUI c, PlantType t)
        {
            var d = PlantDataManager.GetPlantData(t);
            if (!c || d == null) return;
            c.theSeedCost = d.cost;
            c.CD = c.fullCD = d.cd;
            foreach (var texto in new[] { c.text, c.textBg }) if (texto) texto.text = d.cost.ToString();
        }

        static bool Pintar(GameObject raiz, Stopwatch reloj)
        {
            foreach (var carta in raiz.GetComponentsInChildren<CardUI>(true))
            {
                if (!GameAPP.resourcesManager.plantPreviews.TryGetValue(carta.thePlantType, out var v) || !v) continue;
                var r = v.GetComponent<SpriteRenderer>();
                if (!r || !r.sprite) continue;
                int id = r.sprite.GetInstanceID();
                // La carta y su sombra (PacketBg) son hermanas.
                foreach (var im in carta.transform.parent.GetComponentsInChildren<Image>(true))
                    if (im.sprite && im.sprite.GetInstanceID() == id && !Pintor.Arcoiris.Pintar(im, reloj)) return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(InGameUI), nameof(InGameUI.AddCardToBank))]
        static class SoloArcoiris
        {
            [HarmonyPrefix]
            static bool Pre(CardUI card, ref bool __result)
            {
                if (!ModoArcoiris.Activo || GameAPP.theGameStatus != GameStatus.Selecting || !card || Habilidades.EsArcoiris(card.thePlantType)) return true;
                __result = false;
                return false;
            }
        }

        // La planta que se lleva con el ratón antes de plantarla.
        [HarmonyPatch(typeof(CreatePlant), nameof(CreatePlant.CreatePlantPreview))]
        static class VistaPrevia
        {
            [HarmonyPostfix]
            static void Post(GameObject __result) { if (__result && ModoArcoiris.Activo && !__result.name.StartsWith("MurallaEterna")) Pintor.Arcoiris.Pintar(__result); }
        }
    }
}
