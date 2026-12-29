using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using InGameText = Il2CppCore.InGameText;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Jefe final: el Pintor Gris. Un gargantúa con un pincel gigante que roba el color a las plantas.
    static class Jefe
    {
        // ---------- Ajustes ----------
        const int Vida = 30000;
        const float Tamano = 1.3f;
        const float CadaBrochazo = 9f, SegundosGris = 10f;
        const float CadaDibujo = 15f;       // dibuja un zombi nuevo
        const int Premio = 500;             // soles al derrotarlo
        // Por debajo de la mitad de la vida se enfada: más rápido y a más plantas.
        // -----------------------------

        class Gota { public Transform T; public Vector3 De; public Plant A; public float t; }

        public static Zombie Z { get; private set; }
        static readonly List<Gota> gotas = new List<Gota>();
        static readonly System.Random Azar = new System.Random();
        static bool salio, enfadado;
        static float espera, brochazo, dibujo;
        static Transform barra;
        static readonly Sprite[] tramos = new Sprite[51]; // la barra ya dibujada, de vacía a llena
        static Sprite pincel, mancha;

        public static bool Es(Zombie z) => Z && z && z.Pointer == Z.Pointer;

        public static void Reiniciar()
        {
            Z = null; salio = enfadado = false; espera = 3f;
            foreach (var g in gotas) if (g.T) Object.Destroy(g.T.gameObject);
            gotas.Clear();
            if (barra) Object.Destroy(barra.gameObject);
            barra = null;
        }

        public static void Tick(Board b, float dt)
        {
            MoverGotas(dt);
            if (!salio)
            {
                if (b.theMaxWave <= 0 || b.theWave < b.theMaxWave || (espera -= dt) > 0) return;
                Aparecer(b);
                return;
            }
            if (Z == null) return;
            if (!Z || Z.theHealth <= 0) { Derrotado(b); return; }

            if (!enfadado && Z.theHealth < Vida / 2)
            {
                enfadado = true;
                Texto("El Pintor Gris se enfada!");
                brochazo = 0;
            }
            float prisa = enfadado ? 1.6f : 1f;
            if ((brochazo -= dt * prisa) <= 0) { brochazo = CadaBrochazo; Brochazo(enfadado ? 4 : 2); }
            if ((dibujo -= dt * prisa) <= 0)
            {
                dibujo = CadaDibujo;
                float x = Mathf.Clamp(Z.transform.position.x - .8f, 2f, 9f);
                b.GetComponent<CreateZombie>().SetZombie(Azar.Next(b.rowNum), Zombis.Cualquiera(), x);
            }
        }

        public static void Aparecer(Board b, float x = 9.9f)
        {
            salio = true;
            Z = b.GetComponent<CreateZombie>().SetZombie(b.rowNum / 2, ZombieType.Gargantuar, x);
            if (!Z) { Z = null; MelonLogger.Error("No se pudo crear al jefe"); return; }
            Z.theMaxHealth = Vida; Z.theHealth = Vida;
            Z.UpdateHealthText();
            Z.transform.localScale *= Tamano;
            brochazo = 4f; dibujo = 8f;
            CrearBarra();
            Texto("Llega el Pintor Gris! Su pincel roba el color y la habilidad de tus plantas");
        }

        static void Derrotado(Board b)
        {
            Z = null;
            if (barra) Object.Destroy(barra.gameObject);
            barra = null;
            ModoArcoiris.DevolverColor();
            b.GetSun(Premio);
            Texto("El color ha vuelto!");
        }

        static void Texto(string s) { if (InGameText.Instance) InGameText.Instance.ShowText(s, 5f, false); }

        static void Brochazo(int cuantas)
        {
            var objetivos = ModoArcoiris.PlantasConColor().OrderBy(_ => Azar.Next()).Take(cuantas).ToList();
            foreach (var p in objetivos)
            {
                var go = new GameObject("GotaGris");
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = mancha ??= Pintor.Dibujar(64, 64, (x, y) =>
                {
                    float d = (float)Math.Sqrt((x - 32) * (x - 32) + (y - 32) * (y - 32));
                    if (d > 30) return default;
                    if (d > 26) return new Color32(20, 20, 20, 255);
                    return x + y * -1 < -8 && d < 18 ? new Color32(205, 205, 205, 255) : new Color32(130, 130, 130, 255);
                });
                Encima(r, 100);
                go.transform.position = Z.transform.position + new Vector3(-1f, 1.2f);
                gotas.Add(new Gota { T = go.transform, De = go.transform.position, A = p });
            }
        }

        static void MoverGotas(float dt)
        {
            for (int i = gotas.Count - 1; i >= 0; i--)
            {
                var g = gotas[i];
                g.t += dt / .9f;
                if (!g.T || !g.A || g.t >= 1f)
                {
                    if (g.A && g.t >= 1f) ModoArcoiris.QuitarColor(g.A, SegundosGris);
                    if (g.T) Object.Destroy(g.T.gameObject);
                    gotas.RemoveAt(i);
                    continue;
                }
                var p = Vector3.Lerp(g.De, g.A.transform.position + new Vector3(0, .4f), g.t);
                p.y += (float)Math.Sin(g.t * Math.PI) * 1.3f; // en arco
                g.T.position = p;
            }
        }

        /// Después de las animaciones: el juego vuelve a poner el poste, aquí se cambia por el pincel.
        public static void Vestir()
        {
            if (Z == null || !Z) return;
            var palo = Z.transform.Find("Zombie_gargantuar_telephonepole");
            if (palo)
            {
                for (int i = 0; i < palo.childCount; i++) if (palo.GetChild(i).gameObject.activeSelf) palo.GetChild(i).gameObject.SetActive(false);
                if (!palo.gameObject.activeSelf) palo.gameObject.SetActive(true);
                var r = palo.GetComponent<SpriteRenderer>();
                r.enabled = true;
                r.color = Color.white;
                r.sprite = pincel ??= CrearPincel();
            }
            if (barra)
            {
                var p = Z.transform.position + new Vector3(0, 4.1f);
                p.x = Math.Min(p.x, 7.9f); // que no se salga de la pantalla
                barra.position = p;
                int n = (int)Math.Ceiling(Mathf.Clamp01(Z.theHealth / (float)Vida) * 50);
                barra.GetComponent<SpriteRenderer>().sprite = tramos[n] ??= Pintor.Barra(n, new Color32(225, 45, 60, 255), new Color32(255, 120, 125, 255));
            }
        }

        static void CrearBarra()
        {
            var r = new GameObject("VidaPintorGris").AddComponent<SpriteRenderer>();
            Encima(r, 101);
            barra = r.transform;
        }

        // Por encima de cualquier fila.
        public static void Encima(SpriteRenderer r, int orden)
        {
            var capas = SortingLayer.layers;
            int mejor = 0;
            foreach (var n in new[] { "zombie4", "bullet4", "particle4", "particle5", "up" }) { int id = SortingLayer.NameToID(n); if (id != 0) mejor = id; }
            if (mejor == 0 && Z)
            {
                var g = Z.GetComponent<UnityEngine.Rendering.SortingGroup>();
                if (g) mejor = g.sortingLayerID;
                for (int i = 0; i < capas.Length; i++) if (SortingLayer.GetLayerValueFromID(capas[i].id) > SortingLayer.GetLayerValueFromID(mejor) && capas[i].name.ToLower().Contains("bullet")) mejor = capas[i].id;
            }
            r.sortingLayerID = mejor;
            r.sortingOrder = 30000 + orden;
        }

        // Mismo tamaño que el poste original (748x292) para que encaje en la mano.
        static Sprite CrearPincel()
        {
            float Medio(float x) => x < 8 || x > 744 ? 0 : x < 190
                ? 62f * (float)Math.Pow(Math.Sin(Math.Min(1f, (x - 8) / 125f) * Math.PI / 2), .8) * (x > 133 ? 1f - (x - 133) / 57f * .25f : 1f) // cerdas
                : x < 265 ? 44f                                           // casquillo
                : 20f + 8f * (float)Math.Sin((x - 265) / 480f * Math.PI);  // mango
            return Pintor.Dibujar(748, 292, (x, y) =>
            {
                float d = Math.Abs(y - 146), m = Medio(x);
                if (d > m) return default;
                if (d > m - 6 || x < 16 || x > 737 || Math.Abs(x - 190) < 3 || Math.Abs(x - 265) < 3) return new Color32(18, 18, 18, 255);
                float luz = 1f - .45f * ((146 - y) / m * .5f + .5f);
                if (x >= 265) return new Color32((byte)(176 * luz), (byte)(112 * luz), (byte)(58 * luz), 255);
                if (x >= 190) return x % 24 < 4 ? new Color32(90, 90, 95, 255) : new Color32((byte)(215 * luz), (byte)(215 * luz), (byte)(225 * luz), 255);
                // Las cerdas llevan los colores robados.
                Color c = Color.HSVToRGB(((y - 84) / 124f * .85f + 2f) % 1f, .85f, luz);
                return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), 255);
            });
        }

        /// En el modo no se gana hasta que el jefe haya salido y caído.
        static bool FaltaJefe => ModoArcoiris.Activo && (!salio || Z != null);

        [HarmonyPatch(typeof(Il2CppGameLevel.DefaultVictory), nameof(Il2CppGameLevel.DefaultVictory.Check))]
        static class SinTrofeo { [HarmonyPostfix] static void Post(ref bool __result) { if (FaltaJefe) __result = false; } }

        [HarmonyPatch(typeof(Zombie), nameof(Zombie.SetMindControl))]
        static class NoHipnotizable { [HarmonyPrefix] static bool Pre(Zombie __instance) => !Es(__instance); }
    }
}
