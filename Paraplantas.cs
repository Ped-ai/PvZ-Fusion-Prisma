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
    /// Variantes de la Paraplanta Esmeralda. Bloquean como ella, cada bloqueo las carga y con la
    /// carga llena lanzan su efecto. La cadena del juego hasta la Esmeralda es:
    /// paraplanta + margarita, grano de café amarillo, + ajo = Millonaria; paraplanta + col = Paraplanta Col;
    /// Millonaria + Paraplanta Col = Esmeralda. Y al final, Esmeralda + el último ingrediente.
    /// Una variante ya hecha cambia a otra al ponerle encima el último ingrediente de esa otra.
    static class Paraplantas
    {
        public const PlantType Base = PlantType.EmeraldUmbrella;
        const float Tono = .8f, Brillo = .4f; // color de las variantes: más bajo, más oscuro
        const float EsperaBloqueo = .25f; // segundos mínimos entre dos bloqueos que cuentan

        public class Variante
        {
            public int Id, Carga, Vida;                 // Vida 0 = la de la Esmeralda
            public string Nombre, Con, Efecto, Frase;
            public PlantType Final;                     // último ingrediente
            public Color Hoja, Cuerpo;
            public Action<Plant, Zombie> AlBloquear, AlCargar;
            public PlantType Tipo => (PlantType)Id;
            public GameObject Modelo, Vista;
        }

        // ---------- Ajustes: carga = bloqueos necesarios; los daños están en cada efecto, más abajo ----------
        public static readonly Variante[] Todas =
        {
            new Variante { Id = 7779, Nombre = "Paraplanta Tormenta", Final = PlantType.ElectricOnion, Con = "Cebolla Eléctrica", Carga = 6, Hoja = new Color(1f, .78f, .08f), Cuerpo = new Color(.42f, .30f, .95f),
                Efecto = "cada bloqueo lanza un rayo de 120 que salta entre 4 zombis y pierde fuerza en cada salto; con la carga llena, tormenta de 400 en todo el campo que además los ralentiza 4 segundos", Frase = "Todos abren el paraguas cuando empieza la tormenta. Con ella es al revés.", AlBloquear = Descargar, AlCargar = Tormenta },
            new Variante { Id = 7780, Nombre = "Petaseta Millonaria", Final = PlantType.DoomShroom, Con = "Petaseta", Carga = 5, Hoja = new Color(.36f, .17f, .50f), Cuerpo = new Color(.95f, .72f, .15f),
                Efecto = "explosión de 1800 alrededor del zombi, sin dejar cráter, y 200 de dinero por cada baja", Frase = "Tiene dinero de sobra para pagar los destrozos, pero prefiere que los paguen los zombis.", AlCargar = Petaseta },
            new Variante { Id = 7781, Nombre = "Paraplanta Infernal", Final = PlantType.Jalapeno, Con = "Jalapeno", Carga = 4, Hoja = new Color(.92f, .20f, .08f), Cuerpo = new Color(1f, .60f, .10f),
                Efecto = "quema la fila entera del zombi: 900", Frase = "No protege del sol. Lo empeora.", AlCargar = Infernal },
            new Variante { Id = 7782, Nombre = "Paraplanta Glacial", Final = PlantType.IceShroom, Con = "Seta Congelada", Carga = 5, Hoja = new Color(.62f, .90f, 1f), Cuerpo = new Color(.88f, .93f, 1f),
                Efecto = "congela a todos los zombis 4 segundos y les quita 100", Frase = "Llama verano a cualquier cosa por encima de cero.", AlCargar = Glacial },
            new Variante { Id = 7783, Nombre = "Paraplanta Hipnótica", Final = PlantType.HypnoShroom, Con = "Hipnoseta", Carga = 6, Hoja = new Color(1f, .38f, .75f), Cuerpo = new Color(.55f, .95f, .55f),
                Efecto = "hipnotiza al zombi cercano con más vida (jefes, líderes, definitivos, gargantúas y vehículos no)", Frase = "Si miras girar el paraguas, ya es tarde.", AlCargar = Hipnotica },
            new Variante { Id = 7784, Nombre = "Paraplanta Solar", Final = PlantType.SunFlower, Con = "Girasol", Carga = 5, Hoja = new Color(1f, .93f, .35f), Cuerpo = new Color(1f, .55f, .10f),
                Efecto = "15 soles por bloqueo; con la carga llena, 100 soles y cura 500 a las plantas de alrededor", Frase = "Da sombra y sol a la vez. Nadie sabe cómo.", AlBloquear = SolBloqueo, AlCargar = Solar },
            new Variante { Id = 7785, Nombre = "Paraplanta Coraza", Final = PlantType.TallNut, Con = "Nuez Alta", Carga = 4, Vida = 12000, Hoja = new Color(.62f, .40f, .18f), Cuerpo = new Color(.80f, .66f, .45f),
                Efecto = "da 500 de escudo a las plantas de alrededor (hasta 2000)", Frase = "Tres capas de cáscara y ninguna gotera.", AlCargar = Coraza },
            new Variante { Id = 7786, Nombre = "Paraplanta Huracán", Final = PlantType.Blover, Con = "Trébol", Carga = 5, Hoja = new Color(.35f, .85f, .55f), Cuerpo = new Color(.80f, 1f, .92f),
                Efecto = "empuja hacia atrás a todos los zombis (a los jefes no) y les quita 80", Frase = "Es la única a la que le gusta que el viento le dé la vuelta.", AlCargar = Huracan },
            new Variante { Id = 7787, Nombre = "Paraplanta Cereza", Final = PlantType.CherryUmbrella, Con = "Paraplanta de cereza (paraplanta + petacereza)", Carga = 2, Hoja = new Color(.80f, .05f, .16f), Cuerpo = new Color(.30f, .70f, .20f),
                Efecto = "explosión de 600 junto al zombi cada dos bloqueos", Frase = "Dos paraguas, dos cerezas, un solo mal genio.", AlCargar = Cereza }
        };
        // ------------------------------------------------------------------------------------------------------

        static readonly Dictionary<int, Variante> porId = Todas.ToDictionary(v => v.Id);
        public static bool Es(PlantType t) => porId.ContainsKey((int)t);

        class Estado { public Plant planta; public int carga; public float ultimo = -9f; }
        static readonly Dictionary<IntPtr, Estado> estados = new Dictionary<IntPtr, Estado>();
        static readonly List<(Plant p, Zombie z)> pendientes = new List<(Plant, Zombie)>();
        static readonly List<(GameObject go, LineRenderer l, float nace)> rayos = new List<(GameObject, LineRenderer, float)>();
        static Material material;
        static int tablero;

        public static void Iniciar()
        {
            foreach (var v in Todas)
            {
                CustomCore.AddPlantAlmanacStrings(v.Tipo, v.Nombre,
                    "Bloquea como la Paraplanta Esmeralda y conserva su habilidad de pago.\n\n" +
                    $"<color=#3D1400>Vida:</color> <color=red>{(v.Vida > 0 ? v.Vida : 4000)}</color>\n" +
                    $"<color=#3D1400>Efecto:</color> <color=red>{v.Efecto}</color>\n" +
                    $"<color=#3D1400>Carga:</color> <color=red>{v.Carga} bloqueos, y vuelve a empezar</color>\n" +
                    "<color=#3D1400>Límite:</color> <color=red>no frena al Coloso Colgante de Obsidiana, pero su efecto sí lo hiere: si él cae al lado, cuenta como un bloqueo</color>\n" +
                    $"<color=#3D1400>Fusión:</color> <color=red>Paraplanta Esmeralda + {v.Con}</color>\n" +
                    $"<color=#3D1400>Cambio:</color> <color=red>cualquier otra variante + {v.Con}</color>\n" +
                    "<color=#3D1400>Esmeralda:</color> <color=red>Paraplanta Millonaria (paraplanta + margarita + grano de café amarillo + ajo) + Paraplanta Col (paraplanta + col)</color>",
                    v.Frase, 400);
                if (!CustomCore.CustomPlantTypes.Contains(v.Tipo)) CustomCore.CustomPlantTypes.Add(v.Tipo);
                CustomCore.AddFusion(v.Tipo, Base, v.Final);
                CustomCore.AddFusion(v.Tipo, v.Final, Base);
            }
            // Cambiar de variante. Van después de las recetas con la Esmeralda porque el juego
            // toma por padres de una planta los de su primera receta.
            foreach (var v in Todas)
                foreach (var otra in Todas)
                {
                    if (otra == v) continue;
                    CustomCore.AddFusion(v.Tipo, otra.Tipo, v.Final);
                    CustomCore.AddFusion(v.Tipo, v.Final, otra.Tipo);
                }
        }

        public static void CrearModelos(ResourcesManager rm, Transform almacen)
        {
            foreach (var v in Todas)
            {
                Pintor hojas = Pintor.DosTonos(v.Hoja, v.Cuerpo, Tono, Brillo), cuerpo = Pintor.DosTonos(v.Cuerpo, v.Cuerpo, Tono, Brillo);
                GameObject Copia(bool vista)
                {
                    var m = Object.Instantiate((vista ? rm.plantPreviews : rm.plantPrefabs)[Base], almacen);
                    m.name = "Paraplanta" + v.Id + (vista ? "Preview" : "Prefab");
                    m.tag = vista ? "Preview" : "Plant";
                    if (!vista) m.GetComponent<Plant>().thePlantType = v.Tipo;
                    // La Esmeralda es verde entera: las hojas y el cuerpo se distinguen por pieza.
                    foreach (var r in m.GetComponentsInChildren<SpriteRenderer>(true))
                    {
#if PRUEBA
                        if (v.Id == 7779) MelonLogger.Msg($"[PRUEBA] pieza vista={vista} {r.gameObject.name} sprite={(r.sprite ? r.sprite.name : "-")} activa={r.gameObject.activeSelf}");
#endif
                        (EsCuerpo(r.gameObject.name) ? cuerpo : hojas).PintarPieza(r);
                    }
                    return m;
                }
                v.Modelo = Copia(false);
                v.Vista = Copia(true);
            }
        }

        static bool EsCuerpo(string pieza) => new[] { "body", "head", "face", "stem" }.Any(x => pieza.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);

        /// El juego solo deja hacer la Esmeralda en el modo Viaje; sin ella no habría cadena en los demás.
        [HarmonyPatch(typeof(CreatePlant), nameof(CreatePlant.LimTravel))]
        static class EsmeraldaEnTodosLosModos
        {
            [HarmonyPrefix]
            static bool Pre(PlantType __0, ref bool __result)
            {
                if (__0 != Base || Lawnf.IsTravelLevel(GameAPP.theBoardType, GameAPP.theBoardLevel)) return true;
                __result = false;
                return false;
            }
        }

        /// Modificador "Separar" del guante (拆分): el juego suelta las cartas de los padres apuntados en la
        /// planta. Una que cambió de variante tendría a la anterior por madre: siempre son Esmeralda + ingrediente.
        [HarmonyPatch(typeof(Mouse), nameof(Mouse.DisassemblePlant))]
        static class SepararConGuante
        {
            [HarmonyPrefix]
            static void Pre(Plant __0)
            {
#if PRUEBA
                if (Prueba.SinArreglo) return;
#endif
                if (!__0 || !porId.TryGetValue((int)__0.thePlantType, out var v)) return;
                __0.firstParent = Base;
                __0.secondParent = v.Final;
            }
        }

        // ---------- Bloqueos ----------
        static void Anotar(Plant p, Zombie z)
        {
            if (!p || p.dying || !Es(p.thePlantType)) return;
            if (!estados.TryGetValue(p.Pointer, out var e) || !e.planta) estados[p.Pointer] = e = new Estado { planta = p };
            if (Time.time - e.ultimo < EsperaBloqueo) return;
            e.ultimo = Time.time;
            pendientes.Add((p, z)); // el efecto va en el siguiente cuadro: aquí el juego está en mitad del choque
        }

        /// El Coloso atraviesa las paraplantas, pero caer junto a una (3x3) la carga igual que un bloqueo.
        public static void Choque(BungiZombie z)
        {
            foreach (var p in Lawnf.GetAllPlants())
                if (p && Math.Abs(p.thePlantRow - z.theZombieRow) <= 1 && Math.Abs(p.thePlantColumn - z.targetColumn) <= 1) Anotar(p, z);
        }

        [HarmonyPatch(typeof(MoneyUmbrella), nameof(MoneyUmbrella.Block))]
        static class AlBloquearBala
        {
            [HarmonyPrefix]
            static void Pre(MoneyUmbrella __instance, Bullet __0) => Anotar(__instance, __0 ? __0.from_zombie : null);
        }

        [HarmonyPatch(typeof(SuperUmbrella), nameof(SuperUmbrella.BlockEffect))]
        static class AlBloquearZombi
        {
            [HarmonyPostfix]
            static void Post(SuperUmbrella __instance, Zombie __0) => Anotar(__instance, __0);
        }

        // ---------- Para el juego siguen siendo paraplantas de dinero ----------
        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.UmbrellaPlants))]
        static class EsParaplanta { [HarmonyPostfix] static void Post(PlantType __0, ref bool __result) { if (Es(__0)) __result = true; } }

        [HarmonyPatch(typeof(Money), nameof(Money.IsGoldPlant))]
        static class DeDinero { [HarmonyPostfix] static void Post(PlantType __0, ref bool __result) { if (Es(__0)) __result = Money.IsGoldPlant(Base); } }

        [HarmonyPatch(typeof(Money), nameof(Money.GetSuperSkillCost))]
        static class PrecioHabilidad { [HarmonyPostfix] static void Post(PlantType __0, ref int __result) { if (Es(__0)) __result = Money.GetSuperSkillCost(Base); } }

        /// El juego elige la habilidad según el tipo de planta: mientras la lanza, la variante pasa por la original.
        [HarmonyPatch(typeof(Money), nameof(Money.ReinforcePlant))]
        static class HabilidadDePago
        {
            [HarmonyPrefix]
            static void Pre(Plant __0, out PlantType __state)
            {
                __state = PlantType.Nothing;
                if (!__0 || !Es(__0.thePlantType)) return;
                __state = __0.thePlantType;
                __0.thePlantType = Base;
            }
            [HarmonyFinalizer]
            static void Fin(Plant __0, PlantType __state) { if (__state != PlantType.Nothing && __0) __0.thePlantType = __state; }
        }

        // ---------- Ayudas ----------
        static bool Sirve(Zombie z) => z && !z.isMindControlled && !z.isPreview && z.theHealth > 0;
        static Vector2 Centro(Zombie z) => (Vector2)z.transform.position + new Vector2(0, .9f);
        static Vector2 Punta(Plant p) => (Vector2)p.transform.position + new Vector2(0, .8f);

        static List<Zombie> Vivos()
        {
            var l = new List<Zombie>();
            foreach (var z in Board.Instance.zombieArray) if (Sirve(z)) l.Add(z);
            return l;
        }

        static Zombie Cercano(Plant p) { var a = Punta(p); return Vivos().OrderBy(q => (Centro(q) - a).sqrMagnitude).FirstOrDefault(); }
        static Zombie Objetivo(Plant p, Zombie z) => Sirve(z) ? z : Cercano(p);

        static void Golpear(Plant p, Zombie z, int d, DamageType tipo = DamageType.Normal) => z.TakeDamage(d, p.Cast<IDamageMaker>(), tipo, p.thePlantType, false);

        static void Particula(ParticleType t, Vector2 donde, int fila)
        {
            var pm = ParticleManager.GetOrCreate(Board.Instance.transform);
            if (pm) pm.SetParticle(t, donde, fila);
        }

        /// Las plantas de las 3x3 casillas de alrededor, con ella incluida.
        static List<Plant> Vecinas(Plant p)
        {
            var l = new List<Plant>();
            foreach (var q in Lawnf.GetAllPlants())
                if (q && !q.dying && q.thePlantHealth > 0 && Math.Abs(q.thePlantRow - p.thePlantRow) <= 1 && Math.Abs(q.thePlantColumn - p.thePlantColumn) <= 1) l.Add(q);
            return l;
        }

        /// Golpea a todos los zombis en un círculo y devuelve cuántos cayeron.
        static int Explosion(Plant p, Vector2 centro, float radio, int dano, DamageType tipo)
        {
            int bajas = 0;
            foreach (var q in Vivos().Where(q => ((Vector2)q.transform.position - centro).magnitude <= radio).ToList())
            {
                if (!Sirve(q)) continue;
                Golpear(p, q, dano, tipo);
                if (!q || q.theHealth <= 0) bajas++;
            }
            return bajas;
        }

        // ---------- Efectos ----------
        static void Descargar(Plant p, Zombie primero)
        {
            var quedan = Vivos();
            Vector2 desde = Punta(p);
            float dano = 120;
            var z = Objetivo(p, primero);
            for (int i = 0; i < 4 && z; i++)
            {
                var a = Centro(z);
                Rayo(desde, a, .09f);
                quedan.RemoveAll(q => q.Pointer == z.Pointer);
                Particula(ParticleType.ElectricSplat, a, z.theZombieRow);
                Golpear(p, z, (int)dano);
                dano *= .8f; // cada salto pega menos
                desde = a;
                z = quedan.Where(q => Sirve(q) && (Centro(q) - a).magnitude <= 2.5f).OrderBy(q => (Centro(q) - a).sqrMagnitude).FirstOrDefault();
            }
            GameAPP.PlaySound(SoundType.Lighting, .35f, 1f);
        }

        static void Tormenta(Plant p, Zombie _)
        {
            var origen = Punta(p);
            foreach (var z in Vivos().OrderBy(q => (Centro(q) - origen).sqrMagnitude).Take(25))
            {
                var a = Centro(z);
                Rayo(a + new Vector2(UnityEngine.Random.Range(-.6f, .6f), 6f), a, .16f); // cae del cielo
                Particula(ParticleType.ElectricSplat, a, z.theZombieRow);
                Golpear(p, z, 400);
                if (Sirve(z) && !Coloso.Es(z)) z.SetCold(4f, 0, false);
            }
            GameAPP.PlaySound(SoundType.ThunderLightning, .6f, 1f);
            ScreenShake.TriggerShake(.1f);
        }

        static void Petaseta(Plant p, Zombie z)
        {
            z = Objetivo(p, z);
            Vector2 c = z ? z.transform.position : p.transform.position;
            int fila = z ? z.theZombieRow : p.thePlantRow, bajas = Explosion(p, c, 3f, 1800, DamageType.DoomExplode);
            Particula(ParticleType.Doom, c + new Vector2(0, .5f), fila);
            GameAPP.PlaySound(SoundType.DoomShroom, .5f, 1f);
            ScreenShake.TriggerShake(.15f);
            if (bajas > 0) { Board.Instance.GetMoney(bajas * 200); GameAPP.PlaySound(SoundType.MoneyFalls, .5f, 1f); }
        }

        static void Cereza(Plant p, Zombie z)
        {
            z = Objetivo(p, z);
            if (!z) return;
            Vector2 c = z.transform.position;
            int fila = z.theZombieRow;
            Explosion(p, c, 1.6f, 600, DamageType.Explode);
            Particula(ParticleType.BombCloudSmall, c + new Vector2(0, .5f), fila);
            GameAPP.PlaySound(SoundType.CherryBomb, .4f, 1f);
        }

        static void Infernal(Plant p, Zombie z)
        {
            z = Objetivo(p, z);
            int fila = z ? z.theZombieRow : p.thePlantRow;
            float y = z ? z.transform.position.y : p.transform.position.y;
            foreach (var q in Vivos().Where(q => q.theZombieRow == fila).ToList()) if (Sirve(q)) Golpear(p, q, 900, DamageType.Explode);
            for (float x = -5.5f; x < 7f; x += 1.35f) Particula(ParticleType.FireCloud, new Vector2(x, y + .4f), fila);
            GameAPP.PlaySound(SoundType.Jalapeno, .5f, 1f);
        }

        static void Glacial(Plant p, Zombie _)
        {
            foreach (var z in Vivos())
            {
                Golpear(p, z, 100);
                if (Sirve(z) && !Coloso.Es(z)) z.SetFreeze(4f, 0);
            }
            Particula(ParticleType.IceDoomSplat, Punta(p), p.thePlantRow);
            GameAPP.PlaySound(SoundType.Frozen, .6f, 1f);
        }

        static void Hipnotica(Plant p, Zombie _)
        {
            var a = Punta(p);
            var z = Vivos().Where(q => (Centro(q) - a).magnitude <= 5.5f && !Jefe.Es(q) && !TypeMgr.IsBossZombie(q.theZombieType) && !TypeMgr.IsLeaderZombie(q.theZombieType)
                && !TypeMgr.IsGargantuar(q.theZombieType) && !TypeMgr.IsDriverZombie(q.theZombieType) && !TypeMgr.UltimateZombie(q.theZombieType)).OrderByDescending(q => q.theHealth).FirstOrDefault();
            if (!z) return;
            Particula(ParticleType.HypnoPeaSplat, Centro(z), z.theZombieRow);
            z.SetMindControl(0);
            GameAPP.PlaySound(SoundType.HypnoCattail1, .6f, 1f);
        }

        static void SolBloqueo(Plant p, Zombie _) => Board.Instance.GetSun(15f, false);

        static void Solar(Plant p, Zombie _)
        {
            Board.Instance.GetSun(100f, false);
            foreach (var q in Vecinas(p))
            {
                if (q.thePlantHealth < q.thePlantMaxHealth) { q.thePlantHealth = Math.Min(q.thePlantMaxHealth, q.thePlantHealth + 500); q.ReplaceSprite(); q.UpdateText(); }
                Particula(ParticleType.Health, Punta(q), q.thePlantRow);
            }
            GameAPP.PlaySound(SoundType.Points, .5f, 1f);
        }

        static void Coraza(Plant p, Zombie _)
        {
            foreach (var q in Vecinas(p))
            {
                if (q.theShieldHealth < 2000) { q.theShieldHealth = Math.Min(2000, q.theShieldHealth + 500); q.UpdateText(); }
                Particula(ParticleType.Shield_obsidian, (Vector2)q.transform.position + new Vector2(0, .5f), q.thePlantRow);
            }
            GameAPP.PlaySound(SoundType.ShieldHit, .5f, 1f);
        }

        static void Huracan(Plant p, Zombie _)
        {
            foreach (var z in Vivos())
            {
                Golpear(p, z, 80);
                if (Sirve(z) && !Jefe.Es(z) && !TypeMgr.IsBossZombie(z.theZombieType)) z.KnockBack(2f);
            }
            GameAPP.PlaySound(SoundType.Blover, .6f, 1f);
        }

        /// Línea quebrada que se apaga sola.
        static void Rayo(Vector2 a, Vector2 b, float ancho)
        {
            if (!material) material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            Vector2 dir = b - a, lado = new Vector2(-dir.y, dir.x).normalized;
            int n = Mathf.Clamp((int)(dir.magnitude * 3f), 4, 18);
            foreach (var (grosor, color, orden) in new[] { (ancho * 2.6f, new Color(.45f, .3f, 1f, .55f), 0), (ancho, new Color(.85f, .95f, 1f, 1f), 1) })
            {
                var go = new GameObject("RayoTormenta");
                go.transform.SetParent(Board.Instance.transform, true);
                var l = go.AddComponent<LineRenderer>();
                l.material = material;
                l.useWorldSpace = true;
                l.startWidth = grosor; l.endWidth = grosor * .6f;
                l.startColor = l.endColor = color;
                l.sortingLayerName = "UI"; l.sortingOrder = 100 + orden;
                l.positionCount = n + 1;
                var azar = new System.Random((int)(a.x * 911 + b.x * 353 + Time.frameCount)); // el halo sigue al núcleo
                for (int i = 0; i <= n; i++)
                {
                    float q = i == 0 || i == n ? 0 : (float)(azar.NextDouble() - .5) * .5f;
                    var s = a + dir * (i / (float)n) + lado * q;
                    l.SetPosition(i, new Vector3(s.x, s.y, 0));
                }
                rayos.Add((go, l, Time.time));
            }
        }

        public static void Tick()
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero) { tablero = id; estados.Clear(); pendientes.Clear(); rayos.Clear(); }
            if (!b) return;
            for (int i = rayos.Count - 1; i >= 0; i--)
            {
                var (go, l, nace) = rayos[i];
                float v = 1f - (Time.time - nace) / .22f;
                if (go && v > 0) { var c = l.startColor; c.a = Math.Min(c.a, v); l.startColor = l.endColor = c; continue; }
                if (go) Object.Destroy(go);
                rayos.RemoveAt(i);
            }
            if (pendientes.Count == 0) return;
            var ahora = pendientes.ToArray();
            pendientes.Clear();
            foreach (var (p, z) in ahora)
            {
                if (!p || p.dying || !estados.TryGetValue(p.Pointer, out var e) || !porId.TryGetValue((int)p.thePlantType, out var v)) continue;
                try
                {
                    v.AlBloquear?.Invoke(p, z);
                    bool llena = ++e.carga >= v.Carga;
                    if (llena) { e.carga = 0; v.AlCargar(p, z); }
#if PRUEBA
                    Bloqueos[v.Id] = Bloqueos.GetValueOrDefault(v.Id) + 1; if (llena) Cargas[v.Id] = Cargas.GetValueOrDefault(v.Id) + 1;
#endif
                }
                catch (Exception x) { MelonLogger.Error(v.Nombre + ": " + x); }
            }
        }
#if PRUEBA
        public static readonly Dictionary<int, int> Bloqueos = new Dictionary<int, int>(), Cargas = new Dictionary<int, int>();
#endif
    }
}
