using System;
using System.Collections.Generic;
using System.Linq;
using CustomizeLib.MelonLoader;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Cactus + Carnívora. El cuerpo es el del Cactus (con su animación de estirarse) y la boca, la de la Carnívora.
    /// No dispara: se estira y devora. Un estómago para los de tierra y otro para los que vuelan, cada uno con su recarga.
    static class CactusCarnivoro
    {
        // ---------- Ajustes ----------
        public const int Id = 7788;
        public const int Vida = 300, Coste = 275;      // 125 del Cactus + 150 de la Carnívora
        public const float Recarga = 7.5f;
        const float Digestion = 15f;                   // por separado en cada estómago (la Carnívora normal: 30)
        const float Alcance = 3.4f;                    // unas dos casillas y media
        const int Mordida = 500; const float DescansoMordida = 5f; // a los que no caben: gigantes, jefes y definitivos
        const float Subir = .67f, Morder = .30f, Bajar = .68f;
        // -----------------------------
        const string Nombre = "Cactus Carnívoro";
        public static readonly PlantType Tipo = (PlantType)Id;
        public static bool Es(Plant p) => p && p.thePlantType == Tipo;

        enum Fase { Quieto, Subiendo, Mordiendo, Bajando }
        class Estado
        {
            public Plant P; public Animator Anim; public Transform Pivote, Mandibula; public List<SpriteRenderer> Cuerpo; public float Base;
            public float Tierra, Aire, Reloj, Giro, Meta, Barra = -1f; public float TotalTierra = 1f, TotalAire = 1f; public Fase Fase; public Zombie Presa; public bool PresaVuela;
        }
        static readonly Dictionary<IntPtr, Estado> vivos = new Dictionary<IntPtr, Estado>();
        static GameObject modelo, vista;
        static int tablero;

        public static void Iniciar()
        {
            CustomCore.AddPlantAlmanacStrings(Tipo, Nombre,
                "Se estira y devora zombis de tierra y zombis voladores.\n\n" +
                $"<color=#3D1400>Vida:</color> <color=red>{Vida}</color>\n" +
                "<color=#3D1400>Alcance:</color> <color=red>dos casillas y media por delante, en su fila</color>\n" +
                $"<color=#3D1400>Dos estómagos:</color> <color=red>uno para los de tierra y otro para los voladores; cada uno tarda {Digestion} segundos en digerir y no espera al otro</color>\n" +
                $"<color=#3D1400>Presas grandes:</color> <color=red>a gigantes, jefes y zombis definitivos no se los traga: los muerde con {Mordida} de ataque cada {DescansoMordida} segundos</color>\n" +
                "<color=#3D1400>Barra azul:</color> <color=red>se llena mientras digiere; llena, los dos estómagos están libres</color>\n" +
                "<color=#3D1400>Calabaza Carnívora:</color> <color=red>gasta un saco digestivo para vaciarle al instante el estómago más lleno</color>\n" +
                "<color=#3D1400>Fusión:</color> <color=red>Cactus + Carnívora</color>",
                "Siempre tuvo hambre de cielo. Solo le faltaba un cuello a la altura.",
                Coste);
            if (!CustomCore.CustomPlantTypes.Contains(Tipo)) CustomCore.CustomPlantTypes.Add(Tipo);
            CustomCore.AddFusion(Tipo, PlantType.Cactus, PlantType.Chomper);
            CustomCore.AddFusion(Tipo, PlantType.Chomper, PlantType.Cactus);
        }

        // ---------- Aspecto ----------
        static readonly Pintor Morado = new Pintor((p, _) =>
        {
            float max = Math.Max(p.r, Math.Max(p.g, p.b)) / 255f, min = Math.Min(p.r, Math.Min(p.g, p.b)) / 255f, l = (p.r * .3f + p.g * .59f + p.b * .11f) / 255f;
            if (max <= 0 || (max - min) / max < .15f) return p;
            if (p.r > p.g * 1.3f) { byte g = (byte)(l * 150); return new Color32(g, g, (byte)Math.Min(255, g * 1.15f), p.a); } // púas
            Color oscuro = new Color(.10f, .02f, .15f), medio = new Color(.47f, .12f, .63f), claro = new Color(.80f, .52f, .93f);
            Color c = l < .62f ? Color.Lerp(oscuro, medio, l / .62f) : Color.Lerp(medio, claro, (l - .62f) / .38f);
            return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), p.a);
        });
        static readonly Pintor Hoja = new Pintor((p, _) =>
        {
            float l = (p.r * .3f + p.g * .59f + p.b * .11f) / 255f * 1.7f;
            return new Color32((byte)Math.Min(255, l * 62), (byte)Math.Min(255, l * 205), (byte)Math.Min(255, l * 52), p.a);
        });

        public static void CrearModelos(ResourcesManager rm, Transform almacen)
        {
            var m = Object.Instantiate(rm.plantPrefabs[PlantType.Cactus], almacen);
            m.name = "CactusCarnivoroPrefab";
            m.tag = "Plant";
            m.GetComponent<Plant>().thePlantType = Tipo;
            Transform cuerpo = null;
            foreach (var r in m.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Cactus_body1") cuerpo = r.transform;
                if (n is "Cactus_lips" or "Cactus_mouth" or "Cactus_blink1" or "Cactus_blink2") r.sprite = null; // la cara
                else if (n.StartsWith("Cactus_flower")) Hoja.PintarPieza(r);
                else if (EsCuerpo(r)) Morado.PintarPieza(r);
            }
            if (cuerpo) Cabeza(rm.plantPrefabs[PlantType.Chomper].transform, cuerpo);
            modelo = m;

            vista = Object.Instantiate(rm.plantPreviews[PlantType.WallNut], almacen);
            vista.name = "CactusCarnivoroPreview";
            vista.tag = "Preview";
            var s = Pintor.Imagen($"skin{Id}.png", 117.6f);
            vista.GetComponentInChildren<SpriteRenderer>(true).sprite = s ? s : cuerpo.GetComponent<SpriteRenderer>().sprite;
        }

        static bool EsCuerpo(SpriteRenderer r) => r.gameObject.name.StartsWith("Cactus_body") || r.gameObject.name.StartsWith("Cactus_arm");

        static readonly Vector3 Bisagra = new Vector3(-.75f, 2.45f, 0); // dónde se unen las mandíbulas, en las medidas de la Carnívora
        static void Cabeza(Transform carnivora, Transform cuerpo)
        {
            var c = new GameObject("CabezaCarnivora").transform;
            c.gameObject.layer = cuerpo.gameObject.layer;
            c.SetParent(cuerpo, false);
            c.localPosition = new Vector3(-.34f, .66f, 0);
            c.localScale = new Vector3(.92f, .92f, 1);
            var arriba = new GameObject("MandibulaCarnivora").transform;
            arriba.gameObject.layer = cuerpo.gameObject.layer;
            arriba.SetParent(c, false);
            arriba.localPosition = Vector3.zero;
            var capa = cuerpo.GetComponent<SpriteRenderer>().sortingLayerID;
            foreach (var n in new[] { "topjaw", "bottomlip", "underjaw", "spike1", "spike2", "spike3", "spike4", "tongue", "insidemouth" })
            {
                var de = carnivora.Find("Chomper_" + n);
                if (!de) continue;
                var q = Object.Instantiate(de.gameObject, n == "topjaw" || n.StartsWith("spike") ? arriba : c);
                q.transform.localPosition = de.localPosition - Bisagra;
                q.transform.localRotation = de.localRotation;
                q.transform.localScale = de.localScale;
                var r = q.GetComponent<SpriteRenderer>();
                r.sortingLayerID = capa;
                r.sortingOrder += 16; // por delante del cuerpo
            }
        }

        public static void Alta(ResourcesManager rm)
        {
            rm.plantPrefabs[Tipo] = modelo;
            rm.plantPreviews[Tipo] = vista;
            if (!rm.allPlants.Contains(Tipo)) rm.allPlants.Add(Tipo);
        }

        // ---------- No dispara ----------
        [HarmonyPatch(typeof(Cactus), nameof(Cactus.PlantShootUpdate))]
        static class SinDisparo { [HarmonyPrefix] static bool Pre(Cactus __instance) => !Es(__instance); }

        // ---------- Comer ----------
        static bool Vuela(Zombie z) => z.theStatus == ZombieStatus.Flying || TypeMgr.IsAirShipZombie(z.theZombieType);
        static bool Grande(Zombie z)
        {
            var t = z.theZombieType;
            return Coloso.Es(z) || TypeMgr.IsBossZombie(t) || TypeMgr.IsGargantuar(t) || TypeMgr.UltimateZombie(t) || (TypeMgr.BigZombie(t) && !TypeMgr.IsAirShipZombie(t));
        }
        static bool Vale(Estado e, Zombie z)
        {
            if (!z || z.isPreview || z.isMindControlled || z.theHealth <= 0 || z.theZombieRow != e.P.thePlantRow) return false;
            if (z.theStatus is ZombieStatus.Dying or ZombieStatus.Miner_digging or ZombieStatus.Snokle_inWater or ZombieStatus.Bungi_wating or ZombieStatus.Bungi_down or ZombieStatus.Bungi_up or ZombieStatus.Bungi_awake) return false;
            float d = z.transform.position.x - e.P.transform.position.x;
            return d > -.5f && d < Alcance;
        }

        static void Buscar(Estado e, Board b)
        {
            Zombie mejor = null; float cerca = 99;
            foreach (var z in b.zombieArray)
            {
                if (!Vale(e, z) || (Vuela(z) ? e.Aire : e.Tierra) > 0) continue;
                if (vivos.Values.Any(o => o != e && o.Fase != Fase.Quieto && o.Presa && o.Presa.Pointer == z.Pointer) && !Grande(z)) continue; // ya es de otra
                float x = z.transform.position.x;
                if (x - e.P.transform.position.x < cerca) { cerca = x - e.P.transform.position.x; mejor = z; }
            }
            if (!mejor) return;
            e.Presa = mejor; e.PresaVuela = Vuela(mejor);
            e.Fase = Fase.Subiendo; e.Reloj = 0;
            e.Anim.Play("rise", 0, 0);
        }

        /// Hacia dónde se inclina: casi recto para los que vuelan, muy tumbado para los de tierra.
        static float Punteria(Estado e)
        {
            float d = Mathf.Clamp(e.Presa.transform.position.x - e.P.transform.position.x, .2f, Alcance);
            return e.PresaVuela ? -Mathf.Lerp(0, 40, d / Alcance) : -Mathf.Lerp(38, 72, d / Alcance);
        }

        static void Comer(Estado e)
        {
            var z = e.Presa;
            GameAPP.PlaySound(SoundType.Chomp, .6f, 1f);
            bool grande = Grande(z);
            if (grande) z.TakeDamage(Mordida, e.P.Cast<IDamageMaker>(), DamageType.Normal, Tipo, true);
            else z.Die(2);
            float espera = grande ? DescansoMordida : Digestion;
            if (e.PresaVuela) e.Aire = e.TotalAire = espera; else e.Tierra = e.TotalTierra = espera;
        }

        public static void Tick()
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero) { tablero = id; vivos.Clear(); }
            if (!b || GameAPP.theGameStatus != GameStatus.InGame) return;
            try
            {
                foreach (var p in Lawnf.GetAllPlants())
                    if (Es(p) && !p.dying && !vivos.ContainsKey(p.Pointer))
                    {
                        var pv = p.transform.Find("towards");
                        vivos[p.Pointer] = new Estado { P = p, Anim = p.GetComponent<Animator>(), Pivote = pv, Base = pv ? pv.localEulerAngles.z : 0, Cuerpo = p.GetComponentsInChildren<SpriteRenderer>(true).Where(EsCuerpo).ToList(), Mandibula = p.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MandibulaCarnivora") };
                    }
                float dt = Time.deltaTime;
                foreach (var kv in vivos.ToList())
                {
                    var e = kv.Value;
                    if (!e.P || e.P.dying) { vivos.Remove(kv.Key); continue; }
                    e.Tierra = Math.Max(0, e.Tierra - dt); e.Aire = Math.Max(0, e.Aire - dt); e.Reloj += dt;
                    switch (e.Fase)
                    {
                        case Fase.Quieto: e.Meta = 0; if (e.Tierra <= 0 || e.Aire <= 0) Buscar(e, b); break;
                        case Fase.Subiendo:
                            if (!Vale(e, e.Presa)) { Recoger(e); break; }
                            // Los de globo nacen "en tierra" y pasan a volar un instante después: cuenta cómo están ahora.
                            e.PresaVuela = Vuela(e.Presa);
                            if ((e.PresaVuela ? e.Aire : e.Tierra) > 0) { Recoger(e); break; }
                            e.Meta = Punteria(e);
                            if (e.Reloj >= Subir) { e.Fase = Fase.Mordiendo; e.Reloj = 0; Comer(e); }
                            break;
                        case Fase.Mordiendo: if (e.Reloj >= Morder) Recoger(e); break;
                        case Fase.Bajando: e.Meta = 0; if (e.Reloj >= Bajar) { e.Fase = Fase.Quieto; e.Presa = null; } break;
                    }
                    e.Giro = Mathf.MoveTowards(e.Giro, e.Meta, dt * 130f);
                    Cargar(e);
                }
            }
            catch (Exception x) { MelonLogger.Error("Cactus carnívoro: " + x); }
        }

        // ---------- Barra de carga ----------
        /// La misma barra azul de la Carnívora y las calabazas. Con los dos estómagos ocupados, manda el que va más atrasado.
        static void Cargar(Estado e)
        {
            var barra = e.P.healthSlider;
            if (!barra || !barra.progressFill) return;
            float v = 1f - Mathf.Clamp01(Math.Max(e.Tierra / e.TotalTierra, e.Aire / e.TotalAire));
            if (Mathf.Abs(v - e.Barra) < .002f && v < 1f || v == e.Barra) return;
            barra.ProgressFill = e.Barra = v;
        }

        // ---------- Calabaza Carnívora ----------
        // El juego solo busca plantas de la clase Chomper en la casilla, y este es un Cactus. Mismo trato que a
        // ellas: cada segundo mira si está digiriendo, mueve la boca y, en ese gesto, gasta un saco.
        const float Sobra = .5f;                       // si le queda menos que esto, no gasta un saco (como el juego)
        static Estado Digiriendo(ChomperPumpkin c) => vivos.Values.FirstOrDefault(e => e.P && !e.P.dying
            && e.P.thePlantColumn == c.thePlantColumn && e.P.thePlantRow == c.thePlantRow && Math.Max(e.Tierra, e.Aire) > Sobra);

        [HarmonyPatch(typeof(ChomperPumpkin), nameof(ChomperPumpkin.AttributeEvent))]
        static class CalabazaMira
        {
            [HarmonyPostfix]
            static void Post(ChomperPumpkin __instance)
            {
                try { if (__instance.stomach.Count > 0 && Digiriendo(__instance) != null) __instance.GetComponent<Animator>().SetTrigger("chomp"); }
                catch (Exception x) { MelonLogger.Error("Calabaza carnívora: " + x); }
            }
        }

        [HarmonyPatch(typeof(ChomperPumpkin), nameof(ChomperPumpkin.AnimChomp))]
        static class CalabazaMastica
        {
            [HarmonyPrefix] static void Pre(ChomperPumpkin __instance, out int __state) => __state = __instance.stomach.Count;
            [HarmonyPostfix]
            static void Post(ChomperPumpkin __instance, int __state)
            {
                try
                {
                    var llenos = __instance.stomach;
                    if (llenos.Count == 0 || llenos.Count != __state) return; // sin sacos, o ya lo gastó el juego con otra carnívora
                    var e = Digiriendo(__instance);
                    if (e == null) return;
                    var saco = llenos[0];
                    __instance.hideStomach.Add(saco); saco.SetActive(false); llenos.RemoveAt(0);
                    if (e.Tierra >= e.Aire) e.Tierra = 0; else e.Aire = 0;
                }
                catch (Exception x) { MelonLogger.Error("Calabaza carnívora: " + x); }
            }
        }

#if PRUEBA
        public static string Info(Plant p) => vivos.TryGetValue(p.Pointer, out var e) ? $"{e.Fase} reloj {e.Reloj:0.0} tierra {e.Tierra:0.0} aire {e.Aire:0.0} presa {(e.Presa ? e.Presa.theZombieType.ToString() : "-")}" : "SIN ESTADO";
#endif
        static void Recoger(Estado e) { e.Fase = Fase.Bajando; e.Reloj = 0; e.Anim.Play("lower", 0, 0); }

        /// Después de la animación del juego: inclinación del cuerpo y apertura de la boca.
        public static void Posar()
        {
            foreach (var e in vivos.Values)
            {
                if (!e.P) continue;
                foreach (var r in e.Cuerpo) if (r && r.isVisible) Morado.PintarPieza(r); // la animación repone piezas verdes
                if (e.Pivote) e.Pivote.localRotation = Quaternion.Euler(0, 0, e.Base + e.Giro);
                if (!e.Mandibula) continue;
                float cierre; // 0 abierta, 1 cerrada
                if (e.Fase == Fase.Subiendo) cierre = 0;
                else if (e.Fase == Fase.Mordiendo) cierre = Mathf.Clamp01(e.Reloj / .10f);
                else if (e.Tierra > 0 && e.Aire > 0) cierre = .72f + .28f * Mathf.Sin(Time.time * 9f);          // los dos llenos: mastica
                else if (e.Fase == Fase.Bajando) cierre = 1f - Mathf.Clamp01(e.Reloj / Bajar) * .5f;
                else if (e.Tierra > 0 || e.Aire > 0) cierre = .30f + .20f * Mathf.Sin(Time.time * 6f);          // uno libre: sigue atenta
                else cierre = .08f + .08f * Mathf.Sin(Time.time * 2.5f);
                e.Mandibula.localRotation = Quaternion.Euler(0, 0, -36f * cierre);
            }
        }
    }
}
