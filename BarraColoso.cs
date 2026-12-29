using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Barra de jefe del Coloso, como las del juego: el gestor trae una fija por jefe, así que se copia la del
    /// gargantúa de obsidiana y se apunta en su lista; el juego la muestra, la actualiza y la esconde solo.
    static class BarraColoso
    {
        static int hecho;
        static Sprite icono;

        public static void Tick()
        {
            var g = HealthSliderManager.Instance;
            if (!g || g.GetInstanceID() == hecho || g.sliders == null) return;
            hecho = g.GetInstanceID();
            try
            {
                BoardHealthSlider molde = null;
                foreach (var s in g.sliders)
                {
                    if (!s) continue;
                    if (s.zombieType == Coloso.Tipo) return;
                    if (s.zombieType == ZombieType.UltimateGargantuar) molde = s;
                }
                if (!molde) { MelonLogger.Warning("Barra del Coloso: falta la del gargantúa"); return; }
                var b = Object.Instantiate(molde.gameObject, molde.transform.parent).GetComponent<BoardHealthSlider>();
                b.name = "ColosoObsidiana";
                b.id = Coloso.Id;
                b.zombieType = Coloso.Tipo;
                b.gameObject.SetActive(false);
                var i = b.transform.Find("IconBank/Icon");
                if (i && Icono()) { i.GetComponent<Image>().sprite = icono; i.GetComponent<RectTransform>().sizeDelta = new Vector2(170, 170); }
                g.sliders.Add(b);
            }
            catch (Exception e) { MelonLogger.Error("Barra del Coloso: " + e); }
        }

        /// La cara y las hojas, recortadas de su carta.
        static Sprite Icono()
        {
            if (icono) return icono;
            var carta = Coloso.Retrato;
            if (!carta) return null;
            icono = Sprite.Create(carta.texture, new Rect(70, 28, 362, 362), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            icono.hideFlags = HideFlags.HideAndDontSave;
            return icono;
        }
    }
}
