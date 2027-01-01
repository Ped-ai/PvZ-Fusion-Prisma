using System;
using System.Collections.Generic;
using System.Linq;
using CustomizeLib.MelonLoader;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PrismaPea
{
    /// Paraplanta + Patatapum. Como las demás fusiones de la Paraplanta, repele a los zombis a cambio de vida, y la
    /// Maceta Paraguas le da más empuje. Tras cada empuje se entierra un momento. Al quedarse sin vida, o contra un vehículo, explota como la Patatapum; con una
    /// Patata Trébol en su casilla vuelve a enterrarse.
    static class ParaplantaPatapum
    {
        // ---------- Ajustes: los números son la suma de las dos plantas ----------
        public const int Id = 7789, Dano = 1800, Vida = 1000, Coste = 125;
        public const float Recarga = 30f;
        const float Armado = 15f;     // segundos hasta poder explotar
        const int DanoEmpuje = 600;
        // Como NutUmbrella.BlockEffect y CornUmbrella.BlockZombies: distancia, distancia con Maceta Paraguas y alcance.
        const float Empuje = 2f, EmpujeMaceta = 3f, RadioEmpuje = 2f;
        const float Enterrada = 3f;   // segundos bajo tierra tras cada empuje; mientras, no empuja
        const float Abrirse = .75f;   // primero se ve entera la animación de bloqueo
        const float Hundirse = .25f;  // lo que tarda en bajar y en subir
        const float EsperaTrebol = 10f;
        // -------------------------------------------------------------------------
        const string Nombre = "Paraplanta Patapum";
        public static readonly PlantType Tipo = (PlantType)Id;
        public static GameObject Modelo, Vista;

        class Estado { public Plant p; public float nace, empujo = -99f, altura; public bool armada, abajo; public SpriteRenderer tierra; public SpriteRenderer[] piezas; public SpriteRenderer luz; public BoxCollider2D[] cuerpos; }
        static readonly Dictionary<IntPtr, Estado> estados = new Dictionary<IntPtr, Estado>();
        static readonly List<(int col, int fila, Plant trebol)> volver = new List<(int, int, Plant)>();
        static Sprite encendida, apagada;
        static int tablero;

        public static void Iniciar()
        {
            CustomCore.AddPlantAlmanacStrings(Tipo, Nombre,
                "Repele a los zombis con una explosión y protege a las plantas de alrededor como la Paraplanta.\n\n" +
                $"<color=#3D1400>Vida:</color> <color=red>{Vida}</color>\n" +
                $"<color=#3D1400>Empuje:</color> <color=red>{DanoEmpuje} a los zombis cercanos de su fila y los echa hacia atrás. Después se entierra {Enterrada:0} s y vuelve a salir. Pierde 100 de vida con 1 zombi, 150 con 2 a 4 y 250 con 5 o más</color>\n" +
                $"<color=#3D1400>Explosión final:</color> <color=red>{Dano}, al quedarse sin vida o al tocarla un vehículo; tarda {Armado:0} s en armarse</color>\n" +
                "<color=#3D1400>Maceta Paraguas:</color> <color=red>+50 % de empuje</color>\n" +
                "<color=#3D1400>Patata Trébol:</color> <color=red>si hay una en su casilla, vuelve a enterrarse después de explotar</color>\n" +
                "<color=#3D1400>Fusión:</color> <color=red>Paraplanta + Patatapum</color>",
                "Abre el paraguas para los demás. Lo que viene después no lo para ningún paraguas.", Coste);
            if (!CustomCore.CustomPlantTypes.Contains(Tipo)) CustomCore.CustomPlantTypes.Add(Tipo);
            CustomCore.AddFusion(Tipo, PlantType.Umbrellaleaf, PlantType.PotatoMine);
            CustomCore.AddFusion(Tipo, PlantType.PotatoMine, PlantType.Umbrellaleaf);
        }

        static Sprite Arte(string n, float pivoteY = .5f) => Pintor.Imagen($"pata_{n}.png", 200, pivoteY, true);

        /// Las piezas ocupan el sitio de las de la Paraplanta: así sirve su animación.
        public static void CrearModelos(ResourcesManager rm, Transform almacen)
        {
            encendida = Arte("luz"); apagada = Arte("luz0");
            Vista = Object.Instantiate(rm.plantPreviews[PlantType.Umbrellaleaf], almacen);
            Vista.name = "ParaplantaPatapumPreview"; Vista.tag = "Preview";
            Vista.GetComponent<SpriteRenderer>().sprite = Arte("vista", (630f - 400f) / 505f);

            Modelo = Object.Instantiate(rm.plantPrefabs[PlantType.Umbrellaleaf], almacen);
            Modelo.name = "ParaplantaPatapumPrefab"; Modelo.tag = "Plant";
            Modelo.GetComponent<Plant>().thePlantType = Tipo;
            SpriteRenderer hoja = null;
            foreach (var r in Modelo.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Umbrellaleaf_body") r.sprite = Arte("cuerpo", 1.33f / 2.8f); // las piedras bajan el centro del dibujo respecto al del tallo
                else if (n.StartsWith("Umbrellaleaf_leaf"))
                {
                    r.sprite = Arte("hoja" + n[n.Length - 1]);
                    hoja = r;
                }
            }
            var go = new GameObject("Patapum_luz") { layer = hoja.gameObject.layer };
            go.transform.SetParent(hoja.transform.parent, false);
            go.transform.localPosition = new Vector3(.06f, 3.72f, 0);
            var l = go.AddComponent<SpriteRenderer>();
            l.sprite = apagada;
            l.sharedMaterial = hoja.sharedMaterial;
            l.sortingLayerID = hoja.sortingLayerID;
            l.sortingOrder = 11;
            var t = Object.Instantiate(go, Modelo.transform); // lo que asoma mientras está enterrada
            t.name = "Patapum_tierra";
            t.transform.localPosition = Vector3.zero;
            var rt = t.GetComponent<SpriteRenderer>();
            rt.sprite = Arte("tierra", .4f / 2.8f);
            rt.enabled = false;
        }

        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.UmbrellaPlants))]
        static class EsParaplanta { [HarmonyPostfix] static void Post(PlantType __0, ref bool __result) { if (__0 == Tipo) __result = true; } }

        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.IsPotatoMine))]
        static class EsPatata { [HarmonyPostfix] static void Post(PlantType __0, ref bool __result) { if (__0 == Tipo) __result = true; } }

        // Los mismos zombis que pisan una Patatapum: ni los que saltan, ni los que vuelan, ni los hipnotizados.
        static bool Pisa(Zombie z) => z && !z.isMindControlled && !z.beforeDying && z.theHealth > 0 && !((int)z.theStatus is 1 or 2 or 3 or 10 or 14 or 16);

        public static void Tick()
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero) { tablero = id; estados.Clear(); volver.Clear(); }
            if (!b) return;
            foreach (var (col, fila, trebol) in volver.ToArray())
            {
                if (trebol && !trebol.dying) CreatePlant.Instance.SetPlant(col, fila, Tipo, null, default, false, true);
            }
            volver.Clear();
            foreach (var p in Lawnf.GetAllPlants())
            {
                if (!p || p.dying || p.thePlantType != Tipo) continue;
                if (!estados.TryGetValue(p.Pointer, out var e) || e.p != p)
                    estados[p.Pointer] = e = new Estado
                    {
                        p = p, nace = Time.time,
                        luz = p.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.gameObject.name == "Patapum_luz"),
                        tierra = p.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.gameObject.name == "Patapum_tierra"),
                        piezas = p.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.gameObject.name.StartsWith("Umbrellaleaf") || r.gameObject.name == "Patapum_luz").ToArray(),
                        cuerpos = p.GetComponents<BoxCollider2D>(), altura = p.transform.localScale.y
                    };
                if (!e.armada && Time.time - e.nace >= Armado)
                {
                    e.armada = true;
                    if (e.luz) e.luz.sprite = encendida;
                    Particula(ParticleType.PotatoRise, p.transform.position, p.thePlantRow);
                    GameAPP.PlaySound(SoundType.DirtRise, .5f, 1f);
                }
                if (e.armada && e.luz) e.luz.color = Color.Lerp(new Color(.72f, .62f, .62f), Color.white, .5f + .5f * Mathf.Sin(Time.time * 6f));
                Enterrar(p, e);
                bool zombi = false, vehiculo = false;
                foreach (var z in b.zombieArray)
                    if (Pisa(z) && z.theZombieRow == p.thePlantRow && Toca(z, e)) { if (TypeMgr.IsDriverZombie(z.theZombieType)) vehiculo = true; else zombi = true; }
                if (vehiculo && e.armada) Explotar(p);
                else if (zombi && Time.time - e.empujo >= Abrirse + Enterrada + Hundirse * 2 && Repeler(p)) e.empujo = Time.time;
            }
        }

        /// Baja, queda la bola entre las piedras, y vuelve a salir.
        static void Enterrar(Plant p, Estado e)
        {
            float t = Time.time - e.empujo - Abrirse;
            bool abajo = t >= Hundirse && t < Hundirse + Enterrada;
            float k = t < 0 ? 1 : t < Hundirse ? 1 - t / Hundirse : abajo ? 1 : Mathf.Min(1, (t - Hundirse - Enterrada) / Hundirse);
            var s = p.transform.localScale;
            p.transform.localScale = new Vector3(s.x, e.altura * Mathf.Max(.08f, k), s.z);
            if (abajo == e.abajo) return;
            e.abajo = abajo;
            foreach (var r in e.piezas) if (r) r.enabled = !abajo;
            if (e.tierra) e.tierra.enabled = abajo;
            Particula(ParticleType.PotatoRise, p.transform.position, p.thePlantRow);
            GameAPP.PlaySound(SoundType.DirtRise, .4f, 1f);
        }

        static bool Toca(Zombie z, Estado e)
        {
            var c = z.GetComponent<BoxCollider2D>();
            return c && c.enabled && e.cuerpos.Any(q => q && q.enabled && q.bounds.Intersects(c.bounds));
        }

        static bool Repeler(Plant p)
        {
            var hoja = p.Cast<Umbrellaleaf>();
            float fuerza = hoja.UmbrellaPot ? EmpujeMaceta : Empuje;
            Vector2 centro = (Vector2)p.transform.position + new Vector2(0, .5f);
            int n = 0;
            foreach (var z in Board.Instance.zombieArray.ToArray())
            {
                if (!Pisa(z) || z.theZombieRow != p.thePlantRow || TypeMgr.IsDriverZombie(z.theZombieType)) continue;
                var c = z.GetComponent<BoxCollider2D>();
                if (!c || !c.enabled || ((Vector2)c.bounds.ClosestPoint(centro) - centro).magnitude > RadioEmpuje) continue;
                n++;
                z.TakeDamage(DanoEmpuje, p.Cast<IDamageMaker>(), (DamageType)4, Tipo, true); // true: los 600 enteros, sin la rebaja contra gigantes
                if (z && z.theHealth > 0) z.KnockBack(fuerza, Zombie.KnockBackReason.ByUmbrella);
            }
            if (n == 0) return false;
            p.GetComponent<Animator>().SetTrigger("block");
            GameAPP.PlaySound((SoundType)106, .5f, 1f);
            GameAPP.PlaySound(SoundType.PotatoMine, .25f, 1.2f);
#if PRUEBA
            Empujes++;
#endif
            p.TakeDamage(n == 1 ? 100 : n <= 4 ? 150 : 250, p.Cast<IDamageMaker>(), DamageType.Normal, PlantType.Nothing, false);
            return true;
        }

        /// Ya armada, aplastarla también la hace explotar (PotatoMine.OnCrash).
        [HarmonyPatch(typeof(Plant), nameof(Plant.Crashed))]
        static class AlAplastar
        {
            [HarmonyPrefix]
            static bool Pre(Plant __instance)
            {
                if (!__instance || __instance.thePlantType != Tipo || __instance.dying || !estados.TryGetValue(__instance.Pointer, out var e) || !e.armada) return true;
                Explotar(__instance);
                return false;
            }
        }

        /// Sin vida y ya armada: lo último que hace es explotar.
        [HarmonyPatch(typeof(Plant), nameof(Plant.Die))]
        static class AlMorir
        {
            [HarmonyPrefix]
            static void Pre(Plant __instance, Plant.DieReason __0)
            {
                if (!__instance || __instance.thePlantType != Tipo || __0 != Plant.DieReason.Default || __instance.thePlantHealth > 0) return;
                if (estados.TryGetValue(__instance.Pointer, out var e) && e.armada) Estallar(__instance);
            }
        }

        static void Particula(ParticleType t, Vector2 donde, int fila)
        {
            var pm = ParticleManager.GetOrCreate(Board.Instance.transform);
            if (pm) pm.SetParticle(t, donde, fila);
        }

        static void Explotar(Plant p) { Estallar(p); p.Die(Plant.DieReason.Default); }

        /// Como PotatoMine.Explode: mismo daño, radio, partícula y sonido.
        static void Estallar(Plant p)
        {
            estados.Remove(p.Pointer); // una sola vez
            int col = p.thePlantColumn, fila = p.thePlantRow;
            Vector3 donde = p.transform.position + new Vector3(0, .5f, 0);
            foreach (var q in Lawnf.GetAllPlants())
                if (q && !q.dying && q.thePlantType == PlantType.BloverMine && q.thePlantColumn == col && q.thePlantRow == fila && q.attributeCountdown == 0)
                { q.attributeCountdown = EsperaTrebol; volver.Add((col, fila, q)); break; }
            AoeDamage.SmallBombPotato(donde, 1f, p.zombieLayer, fila, Dano, Tipo, null);
            Particula(ParticleType.PotaoExplode, donde, 11);
            GameAPP.PlaySound(SoundType.PotatoMine, .5f, 1f);
            ScreenShake.TriggerShake(.15f);
#if PRUEBA
            Explosiones++; MelonLoader.MelonLogger.Msg($"[PRUEBA] nueva explota fila {fila} en {Time.time:0.00} dano={p.attackDamage}");
#endif
        }
#if PRUEBA
        public static int Explosiones, Empujes;
#endif
    }
}
