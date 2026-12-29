using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Animación al entrar en el Modo Arcoíris: un telón de siete colores, un arco que se dibuja,
    /// el título letra a letra y estrellas al abrirse. No bloquea los clics ni detiene el juego.
    static class Entrada
    {
        const string Titulo = "MODO ARCOÍRIS";
        const float Abre = 1.7f, Fin = 3.6f; // segundos: cuándo se abre el telón y cuándo acaba todo
        const float An = 1920, Al = 1080;

        class Estrella { public RectTransform T; public Image I; public Vector2 V; public float Giro; }
        static GameObject raiz; static float t;
        static readonly List<RectTransform> franjas = new List<RectTransform>();
        static readonly List<(RectTransform r, TextMeshProUGUI x)> letras = new List<(RectTransform, TextMeshProUGUI)>();
        static readonly List<Estrella> estrellas = new List<Estrella>();
        static Image arco;
        static Sprite dibujoArco, dibujoEstrella;
        static readonly System.Random Azar = new System.Random();
        public static float Segundo => raiz ? t : -1;

        static Color Tono(int i) => Color.HSVToRGB(new[] { 0f, .075f, .15f, .36f, .53f, .63f, .78f }[i % 7], .82f, 1f);

        public static void Empezar()
        {
            Quitar();
            try { Crear(); } catch (Exception e) { MelonLogger.Error("Entrada arcoiris: " + e); Quitar(); }
        }

        public static void Quitar()
        {
            if (raiz) Object.Destroy(raiz);
            raiz = null; franjas.Clear(); letras.Clear(); estrellas.Clear(); arco = null;
        }

        static RectTransform Pieza(string nombre, Transform padre, float ancho, float alto)
        {
            var o = new GameObject(nombre); var r = o.AddComponent<RectTransform>();
            r.SetParent(padre, false); r.sizeDelta = new Vector2(ancho, alto);
            return r;
        }
        static Image Dibujo(RectTransform r, Sprite s, Color c)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s; i.color = c; i.raycastTarget = false;
            return i;
        }

        static void Crear()
        {
            t = 0;
            raiz = new GameObject("EntradaArcoiris");
            var lienzo = raiz.AddComponent<Canvas>();
            lienzo.renderMode = RenderMode.ScreenSpaceOverlay; lienzo.sortingOrder = 32000;
            var escala = raiz.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; escala.referenceResolution = new Vector2(An, Al);
            escala.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // Siete franjas inclinadas, más largas que la pantalla para que la tapen también si es muy ancha.
            var telon = Pieza("Telon", raiz.transform, An, Al); telon.localRotation = Quaternion.Euler(0, 0, 14);
            const float alto = 260;
            for (int i = 0; i < 7; i++)
            {
                var r = Pieza("Franja" + i, telon, 4200, alto + 6);
                r.anchoredPosition = new Vector2(0, (3 - i) * alto);
                Dibujo(r, null, Tono(i)); franjas.Add(r);
            }

            if (!dibujoArco) dibujoArco = DibujarArco();
            if (!dibujoEstrella) dibujoEstrella = DibujarEstrella();
            var a = Pieza("Arco", raiz.transform, 1240, 620); a.anchoredPosition = new Vector2(0, 150);
            arco = Dibujo(a, dibujoArco, Color.white);
            arco.type = Image.Type.Filled; arco.fillMethod = Image.FillMethod.Radial180;
            arco.fillOrigin = (int)Image.Origin180.Bottom; arco.fillClockwise = true; arco.fillAmount = 0;

            for (int i = 0; i < 46; i++)
            {
                double g = Azar.NextDouble() * Math.PI * 2; float v = 350 + (float)Azar.NextDouble() * 1000, m = 34 + (float)Azar.NextDouble() * 62;
                var r = Pieza("Estrella", raiz.transform, m, m); r.localScale = Vector3.zero;
                r.anchoredPosition = new Vector2((float)Math.Cos(g) * 260, (float)Math.Sin(g) * 90);
                estrellas.Add(new Estrella { T = r, I = Dibujo(r, dibujoEstrella, Color.Lerp(Tono(i), Color.white, .25f)), V = new Vector2((float)Math.Cos(g) * v, (float)Math.Sin(g) * v * .7f), Giro = (float)Azar.NextDouble() * 500 - 250 });
            }

            var fuente = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(x => x && x.font).GroupBy(x => x.font.GetInstanceID()).OrderByDescending(g => g.Count()).Select(g => g.First().font).FirstOrDefault();
            int visibles = Titulo.Count(c => c != ' '), n = 0;
            const float paso = 118, hueco = 70;
            float x0 = -((visibles - 1) * paso + hueco) / 2;
            foreach (char c in Titulo)
            {
                if (c == ' ') { x0 += hueco; continue; }
                var r = Pieza("Letra", raiz.transform, 220, 240);
                r.anchoredPosition = new Vector2(x0 + n * paso, -90); r.localScale = Vector3.zero;
                // Sombra detrás y letra blanca-color delante: se lee sobre cualquier franja.
                Letra(Pieza("Sombra", r, 220, 240), c, fuente, new Color(.1f, .05f, .2f, 1)).rectTransform.anchoredPosition = new Vector2(7, -9);
                letras.Add((r, Letra(Pieza("Cara", r, 220, 240), c, fuente, Color.Lerp(Tono(n), Color.white, .72f))));
                n++;
            }
        }
        static TextMeshProUGUI Letra(RectTransform r, char c, TMP_FontAsset f, Color color)
        {
            var x = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (f) x.font = f;
            x.fontSize = 168; x.fontStyle = FontStyles.Bold; x.alignment = TextAlignmentOptions.Center; x.enableWordWrapping = false; x.raycastTarget = false;
            x.color = color; x.text = c.ToString();
            return x;
        }

        static float Tramo(float desde, float dura) => Mathf.Clamp01((t - desde) / dura);
        static float Suave(float k) => k * k * (3 - 2 * k);
        static float Rebote(float k) { if (k <= 0) return 0; if (k >= 1) return 1; float u = k - 1; return 1 + 2.7f * u * u * u + 1.7f * u * u; }

        public static void Tick()
        {
            if (!raiz) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .04f); // el tirón de la carga no se come la animación
            t += dt;
            if (t >= Fin) { Quitar(); return; }
            float fuera = Suave(Tramo(Fin - .55f, .55f));
            arco.fillAmount = Suave(Tramo(.25f, .95f));
            arco.color = new Color(1, 1, 1, 1 - fuera);
            float late = 1 + .05f * Mathf.Sin(Tramo(Abre - .1f, .5f) * Mathf.PI) + .25f * fuera;
            arco.rectTransform.localScale = new Vector3(late, late, 1);
            for (int i = 0; i < franjas.Count; i++)
            {
                float k = Tramo(Abre + i * .07f, .65f); k *= k * k;
                franjas[i].anchoredPosition = new Vector2((i % 2 == 0 ? 1 : -1) * k * 4400, franjas[i].anchoredPosition.y);
            }
            for (int i = 0; i < letras.Count; i++)
            {
                var (r, _) = letras[i];
                float k = Rebote(Tramo(.45f + i * .065f, .38f)), ola = t > 1.3f ? Mathf.Sin((t - 1.3f) * 7 - i * .55f) * 16 : 0;
                float s = k * (1 - Suave(Tramo(Fin - .5f + i * .012f, .33f)));
                r.localScale = new Vector3(s, s, 1);
                r.localRotation = Quaternion.Euler(0, 0, (1 - k) * 70);
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, -90 + (1 - k) * 260 + ola);
            }
            float e = t - Abre;
            foreach (var x in estrellas)
            {
                if (e <= 0) break;
                x.T.anchoredPosition += (x.V * Mathf.Exp(-1.6f * e) + new Vector2(0, -260 * e)) * dt;
                x.T.localRotation = Quaternion.Euler(0, 0, x.Giro * e);
                float s = Mathf.Min(1, e * 8) * (1 - Suave(Tramo(Fin - .9f, .8f))) * (.8f + .2f * Mathf.Sin(e * 14 + x.Giro));
                x.T.localScale = new Vector3(s, s, 1);
            }
        }

        static Color32 A32(Color c, float alfa) => new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(255 * Mathf.Clamp01(alfa)));

        static Sprite DibujarArco() => Pintor.Dibujar(620, 310, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 309.5f) * (x - 309.5f) + y * y), k = (306 - d) / 17f; // siete bandas de 17
            float borde = Mathf.Min(306 - d, d - 187);
            if (borde <= 0) return default;
            var c = Tono(Mathf.Clamp((int)k, 0, 6));
            return A32(Color.Lerp(c, Color.white, .3f * Mathf.Abs(Mathf.Sin(k * Mathf.PI))), borde / 2);
        });

        static Sprite DibujarEstrella() => Pintor.Dibujar(96, 96, (x, y) =>
        {
            float dx = x - 47.5f, dy = y - 47.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
            float paso = Mathf.PI * 2 / 5, a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(dx, dy), paso) - paso / 2) / (paso / 2); // 1 en la punta, 0 en el valle
            return A32(Color.white, (Mathf.Lerp(20, 46, a * a * .55f + a * .45f) - d) / 1.5f);
        });
    }
}
