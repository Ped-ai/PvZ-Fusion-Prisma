using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Copia sprites del juego cambiando el color: arcoíris (plantas) o gris (zombis).
    class Pintor
    {
        public static readonly Pintor Arcoiris = new Pintor(Prisma);
        public static readonly Pintor Gris = new Pintor(EnGris);
        public static readonly Pintor Obsidiana = new Pintor(EnObsidiana);
        /// Solo el blanco de los ojos.
        public static readonly Pintor OjosRojos = new Pintor((p, _) => Math.Min(p.r, Math.Min(p.g, p.b)) > 185 ? new Color32((byte)Math.Min(255, p.r + 10), (byte)(p.g / 6), (byte)(p.b / 5), p.a) : p);


        readonly Func<Color32, float, Color32> tinte;
        readonly Dictionary<int, Sprite> hechos = new Dictionary<int, Sprite>(); // sprite original -> copia
        readonly HashSet<int> copias = new HashSet<int>();

        readonly Dictionary<int, Sprite> origen = new Dictionary<int, Sprite>(); // copia -> sprite del que salió
        static readonly HashSet<int> intocables = new HashSet<int>();
        public static void NoTocar(Sprite s) => intocables.Add(s.GetInstanceID());

        /// Deshace la pintura: cada pieza vuelve al sprite que tenía antes.
        public void Quitar(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sprite && origen.TryGetValue(r.sprite.GetInstanceID(), out var s) && s) r.sprite = s;
        }

        public static Sprite Dibujar(int w, int h, Func<int, int, Color32> f, float ppu = 100)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(new Il2CppStructArray<Color32>(px));
            t.Apply(true, false);
            var s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), ppu, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            NoTocar(s);
            return s;
        }

        /// Barra de vida ya dibujada, de n = 0 (vacía) a 50 (llena).
        public static Sprite Barra(int n, Color32 color, Color32 brillo) => Dibujar(208, 26, (x, y) =>
            x < 4 || x >= 204 || y < 4 || y >= 22 ? new Color32(10, 10, 10, 255)
            : x < 4 + n * 4 ? (y > 16 ? brillo : color)
            : new Color32(60, 60, 60, 255));

        internal Pintor(Func<Color32, float, Color32> t) { tinte = t; }

        /// Devuelve false si quedaron piezas sin pintar por falta de tiempo en este cuadro.
        public bool Pintar(GameObject go, System.Diagnostics.Stopwatch reloj = null, bool seguir = true)
        {
            bool todo = true;
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) todo &= Pintar(r, reloj, seguir);
            return todo;
        }

        public void PintarPieza(SpriteRenderer r) => Pintar(r, null);

        const int MsPorCuadro = 5; // crear sprites es lento: se reparte para que no haya tirones

        bool Pintar(SpriteRenderer r, System.Diagnostics.Stopwatch reloj, bool seguir = true)
        {
            if (this == Gris)
            {
                // Hielo, veneno, etc. tiñen al zombi: se deja el cambio de brillo, pero en gris.
                var k = r.color;
                if (Math.Max(k.r, Math.Max(k.g, k.b)) - Math.Min(k.r, Math.Min(k.g, k.b)) > .02f)
                { float l = .35f + .65f * (k.r * .3f + k.g * .59f + k.b * .11f); r.color = new Color(l, l, l, k.a); }
            }
            var s = r.sprite;
            if (!Buscar(s, reloj, out var c)) return false;
            if (c)
            {
                r.sprite = c;
                // Si ya se había pintado y volvió al original, es que la animación lo repone en cada cuadro.
                int rid = r.GetInstanceID();
                if (seguir && !pintados.Add(rid) && idsRebeldes.Add(rid)) rebeldes.Add(r);
            }
            return true;
        }

        public bool Pintar(UnityEngine.UI.Image im, System.Diagnostics.Stopwatch reloj)
        {
            if (!Buscar(im.sprite, reloj, out var c)) return false;
            if (c) im.sprite = c;
            return true;
        }

        /// c = copia pintada, o null si no hay nada que cambiar. Devuelve false si no quedó tiempo para crearla.
        bool Buscar(Sprite s, System.Diagnostics.Stopwatch reloj, out Sprite c)
        {
            c = null;
            if (!s) return true;
            int id = s.GetInstanceID();
            if (copias.Contains(id) || intocables.Contains(id) || (this == Arcoiris && Gris.copias.Contains(id))) return true;
            if (!hechos.TryGetValue(id, out c))
            {
                if (reloj != null && reloj.ElapsedMilliseconds >= MsPorCuadro) return false;
                try { c = EsSombra(s.name) ? null : Copia(s); }
                catch (Exception e) { MelonLoader.MelonLogger.Warning("Sprite sin recolorear (" + s.name + "): " + e.Message); c = null; }
                hechos[id] = c;
                if (c) { copias.Add(c.GetInstanceID()); origen[c.GetInstanceID()] = s; }
            }
            return true;
        }

        readonly HashSet<int> pintados = new HashSet<int>(), idsRebeldes = new HashSet<int>();
        readonly List<SpriteRenderer> rebeldes = new List<SpriteRenderer>();

        public void RepasarRebeldes(System.Diagnostics.Stopwatch reloj)
        {
            for (int i = rebeldes.Count - 1; i >= 0; i--)
                if (rebeldes[i]) Pintar(rebeldes[i], reloj); else rebeldes.RemoveAt(i);
        }

        public void Olvidar() { pintados.Clear(); idsRebeldes.Clear(); rebeldes.Clear(); }

        static bool EsSombra(string n) => n.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0;

        // Los atlas no se pueden leer desde la CPU: se pasan por la GPU y se lee solo el trozo del sprite.
        static Color32[] Leer(Texture2D t, int x, int y, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32);
            var antes = RenderTexture.active;
            Graphics.Blit(t, rt);
            RenderTexture.active = rt;
            var c = new Texture2D(w, h, TextureFormat.RGBA32, false);
            c.ReadPixels(new Rect(x, y, w, h), 0, 0);
            c.Apply();
            RenderTexture.active = antes;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = c.GetPixels32();
            Object.Destroy(c);
            return px;
        }

        Sprite Copia(Sprite s)
        {
            var tex = s.texture;
            int w = Mathf.RoundToInt(s.rect.width), h = Mathf.RoundToInt(s.rect.height);
            Vector2[] v = s.vertices, uv = s.uv;
            ushort[] tri = s.triangles;
            float ppu = s.pixelsPerUnit, pvx = s.pivot.x, pvy = s.pivot.y, tw = tex.width, th = tex.height;
            float u0 = 1, u1 = 0, v0 = 1, v1 = 0;
            foreach (var q in uv) { u0 = Math.Min(u0, q.x); u1 = Math.Max(u1, q.x); v0 = Math.Min(v0, q.y); v1 = Math.Max(v1, q.y); }
            int ox = Math.Max(0, (int)Math.Floor(u0 * tw)), oy = Math.Max(0, (int)Math.Floor(v0 * th));
            int ow = Math.Min((int)tw, (int)Math.Ceiling(u1 * tw)) - ox, oh = Math.Min((int)th, (int)Math.Ceiling(v1 * th)) - oy;
            if (ow <= 0 || oh <= 0) return null;
            var src = Leer(tex, ox, oy, ow, oh);
            var dst = new Color32[w * h];
            // El atlas está empaquetado muy junto: se copia solo la malla del sprite, triángulo a triángulo.
            for (int i = 0; i < tri.Length; i += 3)
            {
                int A = tri[i], B = tri[i + 1], C = tri[i + 2];
                float ax = v[A].x * ppu + pvx, ay = v[A].y * ppu + pvy, bx = v[B].x * ppu + pvx, by = v[B].y * ppu + pvy, cx = v[C].x * ppu + pvx, cy = v[C].y * ppu + pvy;
                float d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (Math.Abs(d) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + .5f, py = y + .5f;
                        float l0 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / d;
                        float l1 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / d;
                        float l2 = 1f - l0 - l1;
                        if (l0 < -.001f || l1 < -.001f || l2 < -.001f) continue;
                        int sx = (int)((uv[A].x * l0 + uv[B].x * l1 + uv[C].x * l2) * tw) - ox;
                        int sy = (int)((uv[A].y * l0 + uv[B].y * l1 + uv[C].y * l2) * th) - oy;
                        sx = Math.Min(Math.Max(sx, 0), ow - 1); sy = Math.Min(Math.Max(sy, 0), oh - 1);
                        var p = src[sy * ow + sx];
                        dst[y * w + x] = p.a == 0 ? p : tinte(p, (x / (float)w + y / (float)h) * .5f);
                    }
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Arcoiris_" + s.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(new Il2CppStructArray<Color32>(dst));
            t.Apply(true, true);
            t.hideFlags = HideFlags.HideAndDontSave;
            var n = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(pvx / w, pvy / h), ppu, 0, SpriteMeshType.FullRect);
            n.name = t.name;
            n.hideFlags = HideFlags.HideAndDontSave;
            return n;
        }

        /// Un color para las hojas (azules o verdes en las paraplantas de dinero) y otro para el resto; contornos y ojos quedan igual.
        /// tono: menos de 1 oscurece. brillo: cuánto se acercan al blanco las partes más claras.
        public static Pintor DosTonos(Color hoja, Color cuerpo, float tono, float brillo) => new Pintor((p, _) =>
        {
            float max = Math.Max(p.r, Math.Max(p.g, p.b)) / 255f, min = Math.Min(p.r, Math.Min(p.g, p.b)) / 255f;
            if (max <= 0 || (max - min) / max < .15f) return p;
            float l = (p.r * .3f + p.g * .59f + p.b * .11f) / 255f;
            Color b = p.g > p.r * 1.04f || p.b > p.r ? hoja : cuerpo;
            b *= tono;
            Color q = l < .5f ? Color.Lerp(b * .15f, b, l / .5f) : Color.Lerp(b, Color.white, (l - .5f) / .5f * brillo);
            return new Color32((byte)(q.r * 255), (byte)(q.g * 255), (byte)(q.b * 255), p.a);
        });

        /// De rojo oscuro a amarillo según la luz de cada punto.
        public static readonly Pintor Fuego = new Pintor((p, _) =>
        {
            float l = Mathf.Clamp((p.r * .3f + p.g * .59f + p.b * .11f) / 255f * 1.5f, 0, .999f) * (brasa.Length - 1);
            var c = Color.Lerp(brasa[(int)l], brasa[(int)l + 1], l - (int)l);
            return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), p.a);
        });
        /// Ropa: mismo brillo, en granate.
        public static readonly Pintor Rojizo = new Pintor((p, _) => { int m = Math.Max(p.r, Math.Max(p.g, p.b)); return new Color32((byte)m, (byte)(m * .22f), (byte)(m * .14f), p.a); });
        static readonly Color[] brasa = { new Color(.10f, .01f, .02f), new Color(.60f, .07f, .03f), new Color(.95f, .30f, .04f), new Color(1f, .66f, .12f), new Color(1f, .96f, .62f) };

        /// arte/cartaN.png: retrato del zombi N para su carta, del tamaño de las del juego.
        public static Sprite Carta(int id) => Imagen($"carta{id}.png", 100);

        /// Un PNG de arte/, o null si no está.
        public static Sprite Imagen(string archivo, float ppu, float pivoteY = .5f, bool reducible = false)
        {
            using var f = typeof(Pintor).Assembly.GetManifestResourceStream(archivo);
            if (f == null) return null;
            using var b = new System.IO.MemoryStream();
            f.CopyTo(b);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, reducible) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            ImageConversion.LoadImage(t, b.ToArray());
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, pivoteY), ppu, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        // Vidrio volcánico: del negro al violeta, con facetas.
        static readonly Color[] vidrio = { new Color(.03f, .02f, .06f), new Color(.13f, .07f, .25f), new Color(.30f, .18f, .52f), new Color(.60f, .42f, .88f), new Color(.93f, .85f, 1f) };
        static Color32 EnObsidiana(Color32 p, float pos)
        {
            float l = (p.r * .3f + p.g * .59f + p.b * .11f) / 255f;
            if (l > .12f) l += new[] { -.10f, .12f, -.03f, .18f, -.14f, .06f }[(int)(pos * 13f) % 6]; // facetas
            l = Mathf.Clamp(l * .95f, 0, .999f) * (vidrio.Length - 1);
            var c = Color.Lerp(vidrio[(int)l], vidrio[(int)l + 1], l - (int)l);
            return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), p.a);
        }

        static Color32 EnGris(Color32 p, float _)
        {
            byte g = (byte)((p.r * 77 + p.g * 150 + p.b * 29) >> 8);
            return new Color32(g, g, g, p.a);
        }

        // Cambia el tono y respeta luces y sombras; los contornos negros y los ojos blancos quedan igual.
        static Color32 Prisma(Color32 p, float pos)
        {
            float max = Math.Max(p.r, Math.Max(p.g, p.b)) / 255f, min = Math.Min(p.r, Math.Min(p.g, p.b)) / 255f;
            float sat = max <= 0 ? 0 : (max - min) / max;
            if (sat < .15f) { if (max < .3f || max > .85f) return p; sat = .4f; } // partes grises: color suave
            float hue = pos * 1.15f - .05f; hue -= (float)Math.Floor(hue);
            sat = Math.Min(1f, sat * .95f); max = Math.Min(1f, max * 1.12f);
            float k = hue * 6f; int i = (int)k; float f = k - i;
            float a = max * (1 - sat), b = max * (1 - sat * f), c = max * (1 - sat * (1 - f));
            float r, g, z;
            switch (i % 6) { case 0: r = max; g = c; z = a; break; case 1: r = b; g = max; z = a; break; case 2: r = a; g = max; z = c; break;
                case 3: r = a; g = b; z = max; break; case 4: r = c; g = a; z = max; break; default: r = max; g = a; z = b; break; }
            return new Color32((byte)(r * 255), (byte)(g * 255), (byte)(z * 255), p.a);
        }
    }
}
