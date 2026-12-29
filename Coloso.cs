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
    /// Jefe: un zombi colgado (bungee) de obsidiana. Baja, golpea el suelo, roba plantas, sube y vuelve a bajar
    /// hasta que lo matan. Las paraplantas no lo bloquean ni lo convierten, pero sí le hacen daño, como todas las plantas.
    static class Coloso
    {
        // ---------- Ajustes ----------
        public const int Id = 7790, Vida = 320000;
        const float Tamano = 1.35f;
        const float SegundosArriba = 15f, SegundosAbajo = 20f; // la primera vez baja a los 4 s, como cualquier colgado
        const int DanoSismico = 300;                           // al caer, a las plantas de alrededor (3x3; enfadado 5x5)
        const int RoboExtra = 1, RoboExtraEnfadado = 3;        // plantas de más en cada subida
        const int DanoRobo = 1800;                             // donde roba, a las plantas de alrededor (3x3)
        const int Esquirlas = 5, DanoEsquirla = 500, Refuerzos = 2; // al perder cada cuarto de vida
        const int Mordida = 40;                                // carnívoras: lo mismo que a un gargantúa
        const float SegundosMordida = .5f;                     // cada cuánto muerden
        const int CasillasLejos = 3;                           // distancia mínima entre una visita y la siguiente, si se puede
        const int CadaRondas = 5;                              // Viaje y Supervivencia: última oleada de cada 5 rondas
        const int CadaNivelesAventura = 10, CadaNiveles = 5;   // modos por niveles: última oleada de los niveles múltiplos de esto
        const int CadaOleadasPurgatorio = 25;                  // Purgatorio (100 oleadas): una visita cada tantas
        const int Premio = 1000;                               // soles al derrotarlo
        // -----------------------------
        public const string Nombre = "Coloso Colgante de Obsidiana";
        public static readonly ZombieType Tipo = (ZombieType)Id;
        public static bool Es(Zombie z) => z && z.theZombieType == Tipo;

        class Estado { public BungiZombie Z; public ZombieStatus Antes; public int Cuartos; public bool Enfadado, Elegido; public int Fila = -99, Col = -99; public HashSet<PlantType> Robadas = new HashSet<PlantType>(); public readonly List<(Plant p, Transform padre, Vector3 pos)> Presa = new List<(Plant, Transform, Vector3)>(); }
        static readonly Dictionary<IntPtr, Estado> vivos = new Dictionary<IntPtr, Estado>();
        static readonly System.Random Azar = new System.Random();
        static GameObject modelo;
        static Sprite retrato;
        public static Sprite Retrato => retrato;
        static int tablero, rondaHecha = -1;

        public static void Iniciar()
        {
            CustomCore.AddZombieAlmanacStrings(Id, Nombre,
                "Jefe que baja colgado de una cuerda y no se marcha hasta que lo derrotas.\n\n" +
                $"<color=#3D1400>Vida:</color> <color=red>{Vida}</color>\n" +
                "<color=#3D1400>Obsidiana:</color> <color=red>las paraplantas no lo frenan; no se puede hipnotizar</color>\n" +
                "<color=#3D1400>Punto débil:</color> <color=red>le hacen efecto los golpes de todas las plantas; mientras está en el campo, las que disparan le apuntan desde cualquier fila; las carnívoras lo muerden, pero no pueden comérselo</color>\n" +
                $"<color=#3D1400>Golpe sísmico:</color> <color=red>al caer quita {DanoSismico} a las plantas de alrededor; con menos de la mitad de la vida llega el doble de lejos</color>\n" +
                $"<color=#3D1400>Robo múltiple:</color> <color=red>revienta su objetivo y {RoboExtra} planta más ({RoboExtraEnfadado} con menos de la mitad de la vida), que no vuelven, y quita {DanoRobo} a las de alrededor</color>\n" +
                $"<color=#3D1400>Visitas:</color> <color=red>se queda {SegundosAbajo} segundos en el campo, sube y vuelve a los {SegundosArriba} por otra planta al azar, distinta de la anterior y en otra parte del campo si queda alguna</color>\n" +
                $"<color=#3D1400>Esquirlas:</color> <color=red>cada cuarto de vida perdido lanza {Esquirlas} esquirlas de {DanoEsquirla} y llama a {Refuerzos} zombis colgados; la armadura se le va cayendo</color>\n" +
                $"<color=#3D1400>Aparece:</color> <color=red>en la última oleada: cada {CadaRondas} rondas en Viaje y Supervivencia, cada {CadaNivelesAventura} niveles en Aventura y cada {CadaNiveles} en los demás modos; en Purgatorio, cada {CadaOleadasPurgatorio} oleadas; al caer da {Premio} soles</color>\n" +
                "<color=#3D1400>Guante:</color> <color=red>se puede mover con el guante de zombis mientras está en el campo</color>\n\n" +
                "Le ofrecieron un paraguas. Lo partió en dos y pidió el siguiente.");
        }

        // ---------- Aspecto y alta ----------
        public static void CrearModelo(ResourcesManager rm, Transform almacen)
        {
            var m = Object.Instantiate(rm.zombiePrefabs[ZombieType.BungiZombie], almacen);
            m.name = "ColosoObsidianaPrefab";
            m.tag = "Zombie";
            m.layer = LayerMask.NameToLayer("Zombie");
            m.GetComponent<Zombie>().theZombieType = Tipo;
            m.transform.localScale *= Tamano;
            Transform cabeza = null;
            foreach (var r in m.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Zombie_bungi_head") cabeza = r.transform;
                if (n == "Zombie_bungi_head" || n == "Zombie_bungi_head_scared") Pintor.OjosRojos.PintarPieza(r);
                else if (n.StartsWith("Zombie_bungi") && n != "Zombie_bungi_jaw" && n != "Zombie_bungi_tongue") Pintor.Obsidiana.PintarPieza(r);
            }
            if (cabeza) Armadura(rm, cabeza);
            modelo = m;
            retrato = Pintor.Carta(Id);
        }

        // Piezas de la armadura, en el orden en que se rompen al perder cada cuarto de vida.
        static readonly string[][] roturas = { new[] { "Cadena" }, new[] { "HojaFinaIzq", "HojaFinaDer" }, new[] { "HojaIzq" } };

        /// Hojas de obsidiana (las garras del zombi de garra del juego) y una cadena; siguen a la cabeza.
        static void Armadura(ResourcesManager rm, Transform cabeza)
        {
            Sprite grande = null, fina = null;
            foreach (var r in rm.zombiePrefabs[ZombieType.ObsidianClawZombie].GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r.gameObject.name == "Out1") grande = r.sprite;
                if (r.gameObject.name == "inner1") fina = r.sprite;
            }
            var molde = cabeza.GetComponent<SpriteRenderer>();
            void Pieza(string nombre, Sprite s, float x, float y, float giro, float ex, float ey, int orden)
            {
                if (!s) return;
                var go = new GameObject(nombre);
                go.layer = cabeza.gameObject.layer;
                go.transform.SetParent(cabeza, false);
                go.transform.localPosition = new Vector3(x, y, 0);
                go.transform.localRotation = Quaternion.Euler(0, 0, giro);
                go.transform.localScale = new Vector3(ex, ey, 1);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = s;
                r.color = new Color(1f, .84f, .95f);
                r.sharedMaterial = molde.sharedMaterial;
                r.sortingLayerID = molde.sortingLayerID;
                r.sortingOrder = orden;
            }
            Pieza("HojaDer", grande, .95f, .05f, 24f, .62f, .72f, 34);
            Pieza("HojaIzq", grande, -.95f, .05f, -24f, -.62f, .72f, 34);
            Pieza("HojaFinaDer", fina, .62f, .95f, 18f, .36f, .40f, 6);
            Pieza("HojaFinaIzq", fina, -.62f, .95f, -18f, -.36f, .40f, 6);
            Pieza("Cadena", Cadena(), 0, -.78f, 0, 1f, 1f, 33);
        }

        /// Eslabones alternos (de frente y de canto) colgando en arco.
        static Sprite Cadena()
        {
            const int n = 11; const float paso = 33f;
            return Pintor.Dibujar(384, 110, (x, y) =>
            {
                Color32 color = default;
                for (int i = 0; i < n; i++)
                {
                    float t = (i - (n - 1) / 2f) / ((n - 1) / 2f), cx = 192 + t * paso * (n - 1) / 2f, cy = 26 + 52 * t * t;
                    float ang = (float)Math.Atan2(2 * 52 * t, paso * (n - 1) / 2f), c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                    float u = (x - cx) * c + (y - cy) * s, v = -(x - cx) * s + (y - cy) * c;
                    bool canto = i % 2 == 1;
                    float a = 22f, b = canto ? 6f : 14f, d = (float)Math.Sqrt(u * u / (a * a) + v * v / (b * b));
                    float dentro = canto ? 0 : (float)Math.Sqrt(u * u / (12f * 12f) + v * v / (5f * 5f));
                    if (d > 1f || (!canto && dentro < 1f)) continue;
                    bool borde = d > (canto ? .72f : .86f) || (!canto && dentro < 1.35f);
                    color = borde ? new Color32(10, 5, 18, 255) : v > 2 ? new Color32(150, 120, 190, 255) : new Color32(78, 54, 118, 255);
                }
                return color;
            });
        }

        static void Soltar(BungiZombie z, int cuarto)
        {
            var piezas = roturas[Math.Min(cuarto, roturas.Length) - 1];
            foreach (var r in z.GetComponentsInChildren<SpriteRenderer>(true))
                if (piezas.Contains(r.gameObject.name)) r.gameObject.SetActive(false);
        }

        public static void Alta(ResourcesManager rm)
        {
            rm.zombiePrefabs[Tipo] = modelo;
            if (retrato) rm.zombieSprites[Tipo] = retrato;
            if (!rm.allZombieTypes.Contains(Tipo)) rm.allZombieTypes.Add(Tipo);
            Datos();
        }

        static void Datos()
        {
            var d = ZombieDataManager.zombieDataDic;
            if (d != null && !d.ContainsKey(Tipo)) d.Add(Tipo, new ZombieDataManager.ZombieData { theZombieType = Tipo, theMaxHealth = Vida, theAttackDamage = 0 });
        }
        [HarmonyPatch(typeof(ZombieDataManager), nameof(ZombieDataManager.LoadData))]
        static class AlCargarDatos { [HarmonyPostfix] static void Post() => Datos(); }

        // ---------- Es un jefe: ni sorteos ni hipnosis ----------
        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.IsBossZombie))]
        static class EsJefe { [HarmonyPostfix] static void Post(ZombieType __0, ref bool __result) { if (__0 == Tipo) __result = true; } }
        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.BannedInRandomZombies))]
        static class SinSorteo { [HarmonyPostfix] static void Post(ZombieType __0, ref bool __result) { if (__0 == Tipo) __result = true; } }
        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.NotRandomBungiZombie))]
        static class SinSorteoColgado { [HarmonyPostfix] static void Post(ZombieType __0, ref bool __result) { if (__0 == Tipo) __result = true; } }
        [HarmonyPatch(typeof(Zombie), nameof(Zombie.SetMindControl))]
        static class NoHipnotizable { [HarmonyPrefix] static bool Pre(Zombie __instance) => !Es(__instance); }

        // ---------- Las paraplantas no lo paran ----------
        [HarmonyPatch(typeof(BungiZombie), nameof(BungiZombie.FindUmbrella))]
        static class NoLasVe { [HarmonyPrefix] static bool Pre(BungiZombie __instance, ref bool __result) { if (!Es(__instance)) return true; __result = false; return false; } }
        [HarmonyPatch(typeof(BungiZombie), nameof(BungiZombie.Blocked))]
        static class NoSeBloquea { [HarmonyPrefix] static bool Pre(BungiZombie __instance) => !Es(__instance); }
        [HarmonyPatch(typeof(Umbrellaleaf), nameof(Umbrellaleaf.BlockBungi))]
        static class HojaNoBloquea { [HarmonyPrefix] static bool Pre(BungiZombie __0) => !Es(__0); }
        [HarmonyPatch(typeof(SuperUmbrella), nameof(SuperUmbrella.BlockEffect))]
        static class SinEfecto { [HarmonyPrefix] static bool Pre(Zombie __0) => !Es(__0); }
        [HarmonyPatch(typeof(MoneyUmbrella), nameof(MoneyUmbrella.BlockEffect))]
        static class SinEfectoDinero { [HarmonyPrefix] static bool Pre(Zombie __0) => !Es(__0); }
        [HarmonyPatch(typeof(EmeraldUmbrella), nameof(EmeraldUmbrella.ConvertZombie))]
        static class NoSeConvierte { [HarmonyPrefix] static bool Pre(Zombie __0) => !Es(__0); }
        // MoneyUmbrella.ConvertZombie no se engancha: está vacío y comparte dirección con otros (cierra el juego).
        [HarmonyPatch(typeof(SuperUmbrella), nameof(SuperUmbrella.ConvertZombie))]
        static class NoSeConvierteSuper { [HarmonyPrefix] static bool Pre(Zombie __0) => !Es(__0); }

        /// A los jefes el juego les rebaja al 40 % el daño de las fusiones. A él le entra completo.
        [HarmonyPatch(typeof(BungiZombie), nameof(BungiZombie.GetDamage))]
        static class SinRebaja { [HarmonyPostfix] static void Post(BungiZombie __instance, long __0, ref long __result) { if (__result < __0 && Es(__instance)) __result = __0; } }

        // ---------- Nadie se lo come ----------
        /// Las carnívoras tratan de tragárselo entero: le dan un mordisco y no se quedan masticando.
        [HarmonyPatch(typeof(Chomper), nameof(Chomper.Chomp))]
        static class NoSeTraga
        {
            [HarmonyPrefix]
            static bool Pre(Chomper __instance, Zombie __0)
            {
                if (!Es(__0)) return true;
                if (__0.theHealth > 0) __0.TakeDamage(Mordida, __instance.Cast<IDamageMaker>(), DamageType.Shieldless, __instance.thePlantType, false);
                return false;
            }
        }
        /// La Supercarnívora y las definitivas lo hacen con un golpe de 1.000.000: queda en el ataque de la planta.
        [HarmonyPatch(typeof(Zombie), nameof(Zombie.TakeDamage))]
        static class SinGolpeMortal
        {
            [HarmonyPrefix]
            static void Pre(Zombie __instance, ref int __0, IDamageMaker __1, DamageType __2)
            {
                if (__2 != DamageType.MaxDamage || !Es(__instance)) return;
                var p = __1?.TryCast<Plant>();
                __0 = Math.Min(__0, p && p.attackDamage > 0 ? p.attackDamage : 1800);
            }
        }

        // ---------- No se va ----------
        /// El colgado normal "muere" al llegar arriba con su botín. Este vuelve a apuntar y baja otra vez.
        [HarmonyPatch(typeof(BungiZombie), nameof(BungiZombie.Die))]
        static class NoSeMarcha
        {
            [HarmonyPrefix]
            static bool Pre(BungiZombie __instance, int __0)
            {
                if (!Es(__instance)) return true;
                if (__instance.theHealth <= 0) { Derrotado(__instance); return true; }
                if (__instance.theStatus == ZombieStatus.Bungi_up) Volver(__instance);
                else if (__0 == 2) __instance.TakeDamage(Mordida, null, DamageType.Shieldless, PlantType.Nothing, false); // la carnívora triple traga sin pasar por Chomp
                return false; // tampoco valen las muertes instantáneas
            }
        }

        static void Volver(BungiZombie z)
        {
            vivos.TryGetValue(z.Pointer, out var e);
            if (e != null) SoltarPresa(e);
            z.theStatus = ZombieStatus.Bungi_awake;
            z.SetTarget();
            if (e != null) Elegir(e);
            z.attributeCountDown = SegundosArriba;
        }

        /// SetTarget apunta a una planta al azar, la que sea. Se repite hasta que valga: que se pueda robar (la Muralla
        /// Eterna no) y, si hay de otras, que no sea del mismo
        /// tipo que las que se llevó la última vez. Además va a otra fila y lejos de donde estuvo: el azar puro repite
        /// zona a menudo y parece que no sortea.
        static void Elegir(Estado e)
        {
            e.Elegido = true;
            var robables = Plantas().Where(p => p.thePlantType != Guardian.Tipo).ToList();
            if (robables.Count == 0) return;
            var otras = robables.Where(p => !e.Robadas.Contains(p.thePlantType)).ToList();
            bool Lejos(Plant p) => Math.Abs(p.thePlantRow - e.Fila) + Math.Abs(p.thePlantColumn - e.Col) >= CasillasLejos;
            foreach (var lista in new[] { otras.Where(p => Lejos(p) && p.thePlantRow != e.Fila).ToList(), otras.Where(Lejos).ToList(), otras, robables.Where(Lejos).ToList(), robables })
                for (int i = 0; lista.Count > 0 && i < 400; i++)
                {
                    if (lista.Any(p => p.thePlantRow == e.Z.theZombieRow && p.thePlantColumn == e.Z.targetColumn)) return;
                    e.Z.SetTarget();
                }
        }

        static void Derrotado(BungiZombie z)
        {
            if (!vivos.Remove(z.Pointer)) return;
            Particula(ParticleType.Shield_obsidian, (Vector2)z.transform.position + new Vector2(0, 1f), z.theZombieRow);
            Board.Instance.GetSun(Premio, false);
        }

        /// El juego daba la ronda por ganada con él todavía colgado arriba.
        [HarmonyPatch(typeof(Il2CppGameLevel.DefaultVictory), nameof(Il2CppGameLevel.DefaultVictory.Check))]
        static class SinVictoria { [HarmonyPostfix] static void Post(ref bool __result) { if (vivos.Values.Any(e => e.Z && e.Z.theHealth > 0)) __result = false; } }
        [HarmonyPatch(typeof(Il2CppGameLevel.CustomVictory), nameof(Il2CppGameLevel.CustomVictory.Check))]
        static class SinVictoriaPropia { [HarmonyPostfix] static void Post(ref bool __result) { if (vivos.Values.Any(e => e.Z && e.Z.theHealth > 0)) __result = false; } }

        // ---------- Guante de zombis ----------
        /// El juego no deja mover jefes. A él sí, mientras está en el campo; el golpe y el robo van a donde lo dejen.
        [HarmonyPatch(typeof(Mouse), nameof(Mouse.MoveZombie))]
        static class ConGuante
        {
            [HarmonyPrefix]
            static void Pre(Zombie __0, ref bool __3) { if (Es(__0) && __0.theStatus == ZombieStatus.Default) __3 = true; }
            [HarmonyPostfix]
            static void Post(Mouse __instance, Zombie __0, bool __result)
            {
                if (!__result || !Es(__0) || !vivos.TryGetValue(__0.Pointer, out var e)) return;
                e.Z.targetColumn = __instance.GetColumnFromX(__0.transform.position.x);
                Apuntar(e);
            }
        }

        // ---------- Combate ----------
        static void Particula(ParticleType t, Vector2 donde, int fila) { var pm = ParticleManager.GetOrCreate(Board.Instance.transform); if (pm) pm.SetParticle(t, donde, fila); }
        static List<Plant> Plantas() { var l = new List<Plant>(); foreach (var p in Lawnf.GetAllPlants()) if (p && !p.dying && p.thePlantHealth > 0) l.Add(p); return l; }
        static void Golpear(BungiZombie z, Plant p, int d) => p.TakeDamage(d, z.Cast<IDamageMaker>(), DamageType.Normal, PlantType.Nothing, false);

        /// Las filas de agua no admiten zombis colgados al crearlos: se prueba con las demás.
        static Zombie Crear(Board b, ZombieType tipo, int fila)
        {
            for (int i = 0; i < b.rowNum; i++)
            {
                var z = CreateZombie.Instance.SetZombie((fila + i) % b.rowNum, tipo, 5f);
                if (z) return z;
            }
            return null;
        }

        public static Zombie Aparecer(Board b)
        {
            var z = Crear(b, Tipo, b.rowNum / 2);
            if (!z) MelonLogger.Error("No se pudo crear al Coloso");
            return z;
        }

        static readonly Dictionary<IntPtr, float> disparo = new Dictionary<IntPtr, float>(); // planta -> cuándo le toca
        static readonly Dictionary<IntPtr, Plant> forzadas = new Dictionary<IntPtr, Plant>(); // disparan aunque no lo tengan a tiro

        /// En el campo es blanco de todas. Las que no lo tienen a tiro (otra fila, o él quedó detrás) disparan
        /// igual, con su ataque y su ritmo, y sus proyectiles se desvían hacia él (Desviar).
        static void Apoyo(BungiZombie z)
        {
            float t = Time.time;
            foreach (var p in Plantas())
            {
                var boca = p.TryCast<Chomper>();
                if (boca)
                {
                    // Tras morderlo se quedan esperando un bocado que no llega: se sueltan para que muerdan otra vez.
                    if (p.TryCast<SuperChomper>() || p.theStatus != PlantStatus.Chomper_bite) disparo.Remove(p.Pointer);
                    else if (!disparo.TryGetValue(p.Pointer, out var suelta)) disparo[p.Pointer] = t + SegundosMordida;
                    else if (t >= suelta) { disparo.Remove(p.Pointer); boca.ChompBack(); p.theStatus = PlantStatus.Default; }
                    continue;
                }
                if (p.attackDamage <= 0 || p.thePlantAttackInterval <= 0) continue;
                if (disparo.TryGetValue(p.Pointer, out var toca) && t < toca) continue;
                bool tirador = p.TryCast<Shooter>();
                disparo[p.Pointer] = t + (tirador ? .5f : p.thePlantAttackInterval);
                if (p.SearchZombie()) { Soltar(p); continue; }
                if (tirador)
                {
                    if (!p.keepShooting) { p.keepShooting = true; forzadas[p.Pointer] = p; salio[p.Pointer] = t; continue; }
                    // Las que lanzan en parábola no disparan sin blanco delante: a esas se les da el proyectil de abajo.
                    if (!forzadas.ContainsKey(p.Pointer) || t < salio[p.Pointer] + p.thePlantAttackInterval + .5f) continue;
                    disparo[p.Pointer] = t + p.thePlantAttackInterval;
                }
                // Las que atacan sin proyectil le mandan uno con su daño.
                Vector2 o = p.shoot ? p.shoot.position : p.transform.position + new Vector3(0, .5f, 0);
                var b = CreateBullet.Instance.SetBullet(o.x, o.y, p.thePlantRow, BulletType.Bullet_pea, BulletMoveWay.Track, false);
                if (!b) continue;
                b.Damage = p.attackDamage;
                b.from = p;
                b.fromType = p.thePlantType;
                b.targetZombie = z;
            }
            if (forzadas.Count == 0) return;
            foreach (var b in CreateBullet.Instance.boardEntity.bulletArray.ToArray())
            {
                // El juego no apunta qué planta la disparó: se reconoce por el tipo, la fila y porque acaba de salir de ella.
                if (!b || b.shootByZombie || b.MoveWay == BulletMoveWay.Track) continue;
                var sitio = b.transform.position;
                var de = forzadas.Values.FirstOrDefault(p => p && b.theBulletRow == p.thePlantRow && (b.fromType == p.thePlantType || (int)b.fromType <= 0) && Math.Abs(sitio.x - p.transform.position.x) < 1.6f);
                if (!de) continue;
                salio[de.Pointer] = t;
                b.MoveWay = BulletMoveWay.Track;
                b.targetZombie = z;
            }
        }

        static readonly Dictionary<IntPtr, float> salio = new Dictionary<IntPtr, float>(); // forzada -> último disparo propio visto
        static void Soltar(Plant p) { if (forzadas.Remove(p.Pointer)) p.keepShooting = false; }
        static void SoltarTodas()
        {
            foreach (var p in forzadas.Values) if (p) p.keepShooting = false;
            forzadas.Clear();
        }

        static void Sismo(Estado e)
        {
            var z = e.Z;
            int radio = e.Enfadado ? 2 : 1, fila = z.theZombieRow, col = z.targetColumn;
            foreach (var p in Plantas().Where(p => Math.Abs(p.thePlantRow - fila) <= radio && Math.Abs(p.thePlantColumn - col) <= radio))
            {
                Particula(ParticleType.DirtSplat, p.transform.position, p.thePlantRow);
                Golpear(z, p, DanoSismico);
            }
            GameAPP.PlaySound(SoundType.GargantuarThump, .7f, 1f);
            ScreenShake.TriggerShake(.15f);
        }

        /// Dónde estaban las plantas de la casilla señalada, por si hay que devolver alguna.
        static void Apuntar(Estado e)
        {
            e.Presa.Clear();
            foreach (var p in Plantas().Where(p => p.thePlantRow == e.Z.theZombieRow && p.thePlantColumn == e.Z.targetColumn)) e.Presa.Add((p, p.transform.parent, p.transform.position));
        }

        /// Todo lo que roba revienta en el sitio. Si algo impide morir a una planta (la Muralla Eterna protege a las
        /// demás), el juego la deja colgada de él: subiría viva y volvería a bajar sin poder tocarse.
        static void Robar(Estado e)
        {
            Vector2 sitio = e.Presa.Count > 0 ? (Vector2)e.Presa[0].pos : e.Z.target;
            Nube(sitio, e.Z.theZombieRow);
            var antes = e.Robadas;
            e.Robadas = new HashSet<PlantType>(e.Presa.Where(q => q.p && q.p.thePlantType != Guardian.Tipo).Select(q => q.p.thePlantType));
            SoltarPresa(e);
            int fila = e.Z.theZombieRow, col = e.Z.targetColumn;
            e.Fila = fila; e.Col = col;
            foreach (var p in Plantas().Where(p => (p.thePlantRow != fila || p.thePlantColumn != col) && p.thePlantType != Guardian.Tipo)
                         .OrderBy(p => antes.Contains(p.thePlantType)).ThenBy(_ => Azar.Next()).Take(e.Enfadado ? RoboExtraEnfadado : RoboExtra).ToList())
            {
                Nube(p.transform.position, p.thePlantRow);
                e.Robadas.Add(p.thePlantType);
                p.Die(Plant.DieReason.BySelf); // con BySteal la Muralla Eterna lo impediría
            }
            foreach (var p in Plantas().Where(p => Math.Abs(p.thePlantRow - fila) <= 1 && Math.Abs(p.thePlantColumn - col) <= 1)) Golpear(e.Z, p, DanoRobo);
        }

        /// La misma nube blanca de los zombis atropellados por la podadora.
        static void Nube(Vector2 donde, int fila) => Particula(ParticleType.RandomCloud, donde + new Vector2(0, .5f), fila);

        /// Nada se queda colgado de él: muere, y si no puede (la propia Muralla), vuelve a su sitio.
        static void SoltarPresa(Estado e)
        {
            foreach (var p in e.Z.GetComponentsInChildren<Plant>(true))
            {
                if (!p) continue;
                if (p.thePlantType != Guardian.Tipo) p.Die(Plant.DieReason.BySelf);
                if (!p || p.dying) continue;
                var casa = e.Presa.FirstOrDefault(q => q.p && q.p.Pointer == p.Pointer);
                p.transform.SetParent(casa.p ? casa.padre : Board.Instance.transform, true);
                if (casa.p) p.transform.position = casa.pos;
            }
        }

        static void Romper(Estado e, Board b)
        {
            Particula(ParticleType.Shield_obsidian, (Vector2)e.Z.transform.position + new Vector2(0, 1.2f), e.Z.theZombieRow);
            foreach (var p in Plantas().OrderBy(_ => Azar.Next()).Take(Esquirlas).ToList())
            {
                Particula(ParticleType.Shield_obsidian, (Vector2)p.transform.position + new Vector2(0, .4f), p.thePlantRow);
                Golpear(e.Z, p, DanoEsquirla);
            }
            for (int i = 0; i < Refuerzos; i++) Crear(b, ZombieType.BungiZombie, Azar.Next(b.rowNum));
            GameAPP.PlaySound(SoundType.ShieldHit2, .8f, 1f);
            ScreenShake.TriggerShake(.2f);
            if (e.Cuartos == 2) e.Enfadado = true;
            Soltar(e.Z, e.Cuartos);
        }

        static void Seguir(BungiZombie z)
        {
            z.theMaxHealth = Vida; z.theHealth = Vida; // sin los multiplicadores del modo
            z.UpdateHealthText();
            vivos[z.Pointer] = new Estado { Z = z, Antes = z.theStatus };
        }

        public static void Tick()
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero)
            {
                tablero = id; rondaHecha = -1;
                vivos.Clear(); disparo.Clear(); forzadas.Clear(); salio.Clear();
            }
            if (!b || GameAPP.theGameStatus != GameStatus.InGame) return;
            try { Combate(b); } catch (Exception x) { MelonLogger.Error("Coloso: " + x); }
        }

        /// ¿Sale en esta ronda o nivel? En "yo, zombi" (IZ) no: ahí los zombis los pone el jugador.
        public static bool Toca(int ronda, LevelType modo, int nivel)
        {
            if (Purgatorio.Es(modo, nivel)) return true;
            if (ronda > 0) return ronda % CadaRondas == 0;
            if (nivel <= 0 || modo == LevelType.IZ || modo == LevelType.Nothing) return false;
            return nivel % (modo == LevelType.Advanture ? CadaNivelesAventura : CadaNiveles) == 0;
        }

        static void Combate(Board b)
        {
            int ronda = b.theCurrentSurvivalRound;
            bool purgatorio = Purgatorio.Es(GameAPP.theBoardType, GameAPP.theBoardLevel);
            int turno = purgatorio ? b.theWave / CadaOleadasPurgatorio : ronda; // para que salga una vez por turno
            bool ahoraToca = purgatorio ? b.theWave > 0 && b.theWave % CadaOleadasPurgatorio == 0 : b.theWave >= b.theMaxWave;
            if (turno != rondaHecha && b.theMaxWave > 0 && ahoraToca && Toca(ronda, GameAPP.theBoardType, GameAPP.theBoardLevel))
            {
                rondaHecha = turno;
                bool hay = false; // una partida guardada puede traerlo ya
                foreach (var z in b.zombieArray) if (Es(z) && z.theHealth > 0) hay = true;
                if (!hay) Aparecer(b);
            }
            foreach (var z in b.zombieArray.ToArray())
                if (Es(z) && !z.isPreview && z.theHealth > 0 && !vivos.ContainsKey(z.Pointer)) { var g = z.TryCast<BungiZombie>(); if (g) Seguir(g); }

            if (forzadas.Count > 0 && !vivos.Values.Any(e => e.Z && e.Z.theHealth > 0 && e.Z.theStatus == ZombieStatus.Default)) SoltarTodas();
            foreach (var kv in vivos.ToList())
            {
                var e = kv.Value; var z = e.Z;
                if (!z) { vivos.Remove(kv.Key); continue; }
                var ahora = z.theStatus;
                if (!e.Elegido && ahora == ZombieStatus.Bungi_awake && z.target != Vector2.zero) Elegir(e);
                if (ahora != e.Antes)
                {
                    var antes = e.Antes; e.Antes = ahora;
                    if (antes == ZombieStatus.Bungi_down && ahora == ZombieStatus.Default) { z.attributeCountDown = SegundosAbajo; Paraplantas.Choque(z); Sismo(e); Apuntar(e); }
                    else if (antes == ZombieStatus.Default && ahora == ZombieStatus.Bungi_up) Robar(e);
                }
                if (ahora == ZombieStatus.Default && z.theHealth > 0) Apoyo(z);
                int cuartos = (int)((Vida - z.theHealth) * 4 / Vida);
                if (z.theHealth > 0 && cuartos > e.Cuartos) { e.Cuartos++; Romper(e, b); } // de uno en uno aunque un golpe quite varios
            }
        }
    }
}
