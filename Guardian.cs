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
    /// Superfusión: Supernuez Mecánica (la rosada) + Nuez Alta de Obsidiana. Mientras esté en el campo, las demás plantas no mueren
    /// ni son aplastadas: todo el daño lo recibe ella.
    static class Guardian
    {
        // ---------- Ajustes ----------
        public const int Id = 7778;
        public const int Vida = 40000;            // la suma de las dos: 8000 + 32000
        public const int Tope = 2000;             // lo máximo que le quita un solo golpe (hay zombis que pegan 1.000.000)
        public const int Coste = 500;             // solo si se elige como carta fuera del Modo Arcoíris
        public const float Recarga = 50f;
        const string Nombre = "Muralla Eterna";
        public static readonly PlantType PadreA = PlantType.SuperMachineNut, PadreB = PlantType.UltimateTallNut;
        // -----------------------------

        public static readonly PlantType Tipo = (PlantType)Id;

        static readonly List<Plant> vivas = new List<Plant>();
        static readonly Dictionary<int, float> aplastadas = new Dictionary<int, float>(); // los vehículos aplastan en cada cuadro
        static int avisado;
        static readonly Dictionary<int, float> ultimoEscudo = new Dictionary<int, float>();

        public static void Iniciar(HarmonyLib.Harmony h)
        {
            CustomCore.AddPlantAlmanacStrings(Tipo, Nombre,
                "Mientras siga en el campo, los zombis no pueden matar ni aplastar a las demás plantas: ella recibe todos los golpes.\n\n" +
                $"<color=#3D1400>Vida:</color> <color=red>{Vida}</color>\n" +
                "<color=#3D1400>Aplastamientos:</color> <color=red>inmunes ella y todas las demás; los vehículos se destrozan contra ella</color>\n" +
                $"<color=#3D1400>Resistencia:</color> <color=red>ningún golpe le quita más de {Tope}</color>\n" +
                "<color=#3D1400>Robos:</color> <color=red>los zombis colgados, incluido el Coloso, no pueden llevarse ninguna planta, tampoco a ella</color>\n" +
                "<color=#3D1400>Fusión:</color> <color=red>Supernuez Mecánica + Nuez Alta de Obsidiana</color>\n\n" +
                "Modificadores (se activan en el menú de modificadores; fuera del modo Viaje también despiertan solos al absorber golpes):\n" + Modificadores.Almanaque,
                "Prometió que nadie caería mientras ella siguiera en pie. Lleva la cuenta de los golpes, pero nunca la muestra.",
                Coste);
            if (!CustomCore.CustomPlantTypes.Contains(Tipo)) CustomCore.CustomPlantTypes.Add(Tipo);
            // Las recetas tienen orden: se registran los dos.
            CustomCore.AddFusion(Tipo, PadreA, PadreB);
            CustomCore.AddFusion(Tipo, PadreB, PadreA);
            Modificadores.Registrar();
            Enganchar(h);
        }

        /// Muchas plantas tienen su propia versión de estos métodos: se enganchan todas.
        static void Enganchar(HarmonyLib.Harmony h)
        {
            int n = 0, mal = 0;
            var hechos = new HashSet<IntPtr>();
            foreach (var t in AccessTools.GetTypesFromAssembly(typeof(Plant).Assembly).Where(t => typeof(Plant).IsAssignableFrom(t)))
                foreach (var (metodo, pre) in new[] { ("TakeDamage", nameof(PreDano)), ("Crashed", nameof(PreAplastar)), ("Die", nameof(PreMorir)) })
                    foreach (var m in AccessTools.GetDeclaredMethods(t).Where(m => m.Name == metodo && !m.IsStatic))
                    {
                        // Los métodos vacíos o idénticos comparten dirección, incluso con código ajeno: cada una
                        // se engancha una vez y las vacías se saltan (esas plantas ya ignoran el golpe).
                        // La maceta empieza con un salto que cae dentro de lo que pisa el enganche: el juego se cierra al golpearla
                        // (lo hace ThreeUmbrella). No hace falta: su daño acaba en Plant.TakeDamage, que sí está enganchado.
                        if (t == typeof(Pot) && metodo == "TakeDamage") continue;
                        var dir = Direccion(m);
                        if (dir == IntPtr.Zero || !hechos.Add(dir) || Vacio(dir)) continue;
#if PRUEBA
                        MelonLogger.Msg($"[ENG] {t.Name}.{metodo} {dir.ToInt64():x} {BitConverter.ToString(Bytes(dir, 12))}");
#endif
                        try { h.Patch(m, new HarmonyMethod(typeof(Guardian), pre)); n++; }
                        catch (Exception e) { mal++; MelonLogger.Warning($"Muralla Eterna: {t.Name}.{metodo}: {e.Message}"); }
                    }
            // Algunos zombis (los de pico, el futbolista definitivo...) eliminan la planta sin hacerle daño:
            // hay que saber si la muerte ocurre mientras actúa un zombi.
            foreach (var t in AccessTools.GetTypesFromAssembly(typeof(Zombie).Assembly).Where(t => typeof(Zombie).IsAssignableFrom(t)))
                foreach (var m in AccessTools.GetDeclaredMethods(t).Where(m => !m.IsStatic && (m.Name == "Tick" || m.Name == "AttackPlant")))
                {
                    var dir = Direccion(m);
                    if (dir == IntPtr.Zero || !hechos.Add(dir) || Vacio(dir)) continue;
                    try { h.Patch(m, new HarmonyMethod(typeof(Guardian), nameof(EntraZombi)), new HarmonyMethod(typeof(Guardian), nameof(SaleZombi))); n++; }
                    catch (Exception e) { mal++; MelonLogger.Warning($"Muralla Eterna: {t.Name}.{m.Name}: {e.Message}"); }
                }
            MelonLogger.Msg($"Muralla Eterna: {n} métodos protegidos" + (mal > 0 ? $", {mal} fallidos" : ""));
        }

        static unsafe IntPtr Direccion(System.Reflection.MethodInfo m)
        {
            var campo = Il2CppInterop.Common.Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(m);
            if (campo == null) return IntPtr.Zero;
            var info = (IntPtr)campo.GetValue(null);
            return info == IntPtr.Zero ? IntPtr.Zero : *(IntPtr*)info;
        }

        static byte[] Bytes(IntPtr dir, int n) { var b = new byte[n]; System.Runtime.InteropServices.Marshal.Copy(dir, b, 0, n); return b; }

        /// Un "ret" en los primeros bytes: función vacía o de una sola instrucción.
        static bool Vacio(IntPtr dir)
        {
            var b = Bytes(dir, 3);
            return b[0] == 0xC3 || b[0] == 0xC2 || (b[0] == 0x33 && b[2] == 0xC3) || (b[0] == 0xB0 && b[2] == 0xC3);
        }

        /// Cuerpo de nuez (vida, barra y grietas normales) con la animación de la nuez rosada y su propia skin.
        public static GameObject Modelo(ResourcesManager rm, Transform almacen, bool vista)
        {
            var m = Object.Instantiate((vista ? rm.plantPreviews : rm.plantPrefabs)[PlantType.WallNut], almacen);
            m.name = vista ? "MurallaEternaPreview" : "MurallaEternaPrefab";
            m.tag = vista ? "Preview" : "Plant";
            if (vista) { m.GetComponentInChildren<SpriteRenderer>(true).sprite = Skin(1, .5f); return m; }
            m.GetComponent<Plant>().thePlantType = Tipo;
            Animator de = rm.plantPrefabs[PlantType.SuperMachineNut].GetComponent<Animator>(), a = m.GetComponent<Animator>();
#if PRUEBA
            MelonLogger.Msg($"[PRUEBA] animador rosada root={de.applyRootMotion} modo={de.updateMode} corte={de.cullingMode} avatar={(de.avatar ? de.avatar.name : "-")} | nuez root={a.applyRootMotion} modo={a.updateMode} corte={a.cullingMode} avatar={(a.avatar ? a.avatar.name : "-")}");
#endif
            a.runtimeAnimatorController = de.runtimeAnimatorController;
            a.applyRootMotion = de.applyRootMotion; // si no, la animación saca la planta de su casilla
            a.updateMode = de.updateMode;
            a.cullingMode = de.cullingMode;
            int n = 1;
            foreach (var pieza in new[] { "Wallnut_body", "Wallnut_cracked1", "Wallnut_cracked2" })
                m.transform.Find(pieza).GetComponent<SpriteRenderer>().sprite = Skin(n++, 246f / 960f); // apoyada en el suelo como la nuez
            return m;
        }

        /// arte/skinN.png: 1 entera, 2 agrietada, 3 muy dañada.
        static Sprite Skin(int n, float pivoteY)
        {
            using var f = typeof(Guardian).Assembly.GetManifestResourceStream($"skin{n}.png");
            using var b = new System.IO.MemoryStream();
            f.CopyTo(b);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            ImageConversion.LoadImage(t, b.ToArray());
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, pivoteY), 117.6f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        // ---------- Cada cuadro ----------
        public static void Tick()
        {
            actuando = 0;
            vivas.Clear();
            if (!Board.Instance) { aplastadas.Clear(); ultimoEscudo.Clear(); Modificadores.Tick(vivas); return; }
            foreach (var p in Lawnf.GetAllPlants()) if (p && p.thePlantType == Tipo && !p.dying && p.thePlantHealth > 0) vivas.Add(p);
            int tablero = Board.Instance.GetInstanceID();
            if (vivas.Count > 0 && avisado != tablero && Il2CppCore.InGameText.Instance)
            {
                avisado = tablero; // una vez por partida
                Il2CppCore.InGameText.Instance.ShowText("Muralla Eterna: nadie muere mientras siga en pie", 4f, false);
            }
            Modificadores.Tick(vivas);
        }

        // ---------- Protección ----------
        /// La muralla que recibe el golpe dado a esta planta, o null si no está protegida.
        static Plant Protectora(Plant p)
        {
            if (vivas.Count == 0 || !p || p.thePlantType == Tipo) return null;
            Plant mejor = null;
            foreach (var g in vivas) if (g && !g.dying && g.thePlantHealth > 0 && (!mejor || g.thePlantHealth > mejor.thePlantHealth)) mejor = g;
            return mejor;
        }

        static void Absorber(Plant g, int d, Plant protegida, IDamageMaker de)
        {
            if (EnSuLugar(Math.Min(d, Tope), de)) { if (protegida) Destello(protegida); return; }
            d = Modificadores.Golpe(Math.Min(d, Tope), de);
            int queda = Math.Max(0, d - g.theShieldHealth);
            if (g.theShieldHealth > 0) g.theShieldHealth = Math.Max(0, g.theShieldHealth - d);
            g.thePlantHealth = Math.Max(0, g.thePlantHealth - queda);
            if (g.thePlantHealth <= 0 && !Rescate(g)) Modificadores.Renace(g);
#if PRUEBA
            if (Modo != "sinrefrescar")
#endif
            { g.ReplaceSprite(); // grietas
            g.UpdateText(); }   // barra de vida normal
            if (protegida) Destello(protegida);
            if (g.thePlantHealth <= 0) g.Die(Plant.DieReason.Default);
        }

        // El daño de la muralla no pasa por el juego, así que hay que avisar a los jalapeños de obsidiana.
        static bool cediendo;       // el golpe ya es del jalapeño: no devolverlo a la muralla
        static IntPtr tanteando;    // muralla a cero mientras se busca quién la salve: que el juego no la mate aún

        /// Jalapeño de Obsidiana: recibe los golpes en lugar de las plantas de todo el campo.
        static bool EnSuLugar(int d, IDamageMaker de)
        {
            if (cediendo) return false;
            foreach (var p in Lawnf.GetAllPlants())
            {
                if (!p || p.dying || p.thePlantHealth <= 0 || p.thePlantType != PlantType.ObsidianJalapeno) continue;
                cediendo = true;
                try { int v = p.thePlantHealth; p.TakeDamage(d, de, DamageType.Normal, PlantType.Nothing, false); if (!p || p.dying || p.thePlantHealth < v) return true; }
                catch (Exception e) { MelonLogger.Error("Jalapeño de obsidiana: " + e.Message); }
                finally { cediendo = false; }
            }
            return false;
        }

        /// El definitivo gasta una carga para salvar a la planta que iba a morir y curar a todas.
        /// Va antes que Renacer, que solo vale una vez por partida.
        static bool Rescate(Plant g)
        {
            tanteando = g.Pointer;
            try { g.ResolveZeroHealth(); return g && !g.dying && g.thePlantHealth > 0; }
            catch (Exception e) { MelonLogger.Error("Rescate de la Muralla: " + e.Message); return false; }
            finally { tanteando = IntPtr.Zero; }
        }

        /// El mismo escudo de hexágonos que lanza la nuez rosada al proteger.
        static void Destello(Plant p)
        {
#if PRUEBA
            if (Modo == "sinescudo") return;
#endif
            int id = p.GetInstanceID();
            if (ultimoEscudo.TryGetValue(id, out var t) && Time.time - t < .5f) return;
            ultimoEscudo[id] = Time.time;
            var pm = ParticleManager.GetOrCreate(Board.Instance.transform);
            if (pm) pm.SetParticle(ParticleType.Shield_machineNut, (Vector2)p.transform.position + new Vector2(0, .5f), p.thePlantRow);
        }

        static bool PreDano(Plant __instance, int __0, IDamageMaker __1)
        {
            int damage = __0; // por posición: cada planta nombra sus parámetros a su manera
            if (damage <= 0 || vivas.Count == 0 || !__instance || cediendo) return true;
#if PRUEBA
            if (damage >= 400 && Modo != "sinatacante") MelonLogger.Msg($"[PRUEBA] golpe {damage} a {__instance.thePlantType} de {(__1 == null ? "null" : __1.TryCast<Il2CppSystem.Object>()?.GetIl2CppType().Name)}");
#endif
#if PRUEBA
            if (Modo == "sinatacante") { var gg = Protectora(__instance); if (!gg) return true; Absorber(gg, damage, __instance, null); return false; }
#endif
            if (HayMuralla && EsAplaston(__1, out var z))
            {
                // Contra la muralla el vehículo revienta, como con la nuez de obsidiana. Las protegidas
                // no revientan nada: el vehículo rebota en su escudo. El golpe no hace daño a nadie.
                if (__instance.thePlantType == Tipo && TypeMgr.IsDriverZombie(z.theZombieType)) { z.KillByCaltrop(); GameAPP.PlaySound(77, .5f, 1f); }
                else Parar(__instance);
                return false;
            }
            // El calabaza aplasta con un objeto aparte que no es un zombi.
            if (HayMuralla && __1?.TryCast<ZombieSquash>()) { Parar(__instance); return false; }
            var g = Protectora(__instance);
            if (!g)
            {
                if (__instance.thePlantType != Tipo || __instance.dying) return true;
                Absorber(__instance, damage, null, __1); // golpe directo a la muralla
                __instance.FlashOnce();
                return false;
            }
            Absorber(g, damage, __instance, __1);
            return false;
        }

        static bool EsAplaston(IDamageMaker de, out Zombie z)
        {
            z = de?.TryCast<Zombie>();
            if (!z) return false;
            var t = z.theZombieType;
            return TypeMgr.IsDriverZombie(t) || TypeMgr.IsGargantuar(t) || t == ZombieType.SquashZombie || t == ZombieType.JalaSquashZombie;
        }

        /// Aplastamiento parado: suena lo mismo que un vehículo contra la nuez de obsidiana.
        static void Parar(Plant p)
        {
            int id = p.GetInstanceID();
            if (aplastadas.TryGetValue(id, out var t) && Time.time - t <= 1f) return;
            aplastadas[id] = Time.time;
            GameAPP.PlaySound(77, .5f, 1f);
            GameAPP.PlaySound(73, .5f, 1f);
            if (p.thePlantType != Tipo) Destello(p);
        }

        /// Para el juego, todas son tan inaplastables como la nuez de obsidiana: los vehículos
        /// revientan al chocar, con sus sonidos de siempre.
        [HarmonyPatch(typeof(TypeMgr), nameof(TypeMgr.UncrashablePlant))]
        static class Inaplastables
        {
            [HarmonyPostfix]
            static void Post(Plant plant, ref bool __result) {
#if PRUEBA
                if (Modo == "sinlista") return;
#endif
                if (!__result && plant && HayMuralla) __result = true;
            }
        }

        static int actuando; // zombis en plena acción; se pone a cero en cada cuadro
        static void EntraZombi() => actuando++;
        static void SaleZombi() => actuando--;

        public static bool HayMuralla { get { foreach (var g in vivas) if (g && !g.dying && g.thePlantHealth > 0) return true; return false; } }

        /// Lo que aplasta sin preguntar si la planta es inaplastable.
        static bool PreAplastar(Plant __instance)
        {
            if (!__instance || !HayMuralla) return true;
            Parar(__instance);
            return false;
        }

        /// Red de seguridad para lo que mata sin pasar por el daño. Fusionar, la pala y las plantas
        /// que se gastan solas (cerezas, jalapeños...) siguen funcionando.
        static bool PreMorir(Plant __instance, Plant.DieReason __0)
        {
            if (cediendo) return true;
            if (tanteando != IntPtr.Zero && __instance && __instance.Pointer == tanteando) return false;
            var reason = __0;
            var g = Protectora(__instance);
            if (!g) return true;
            bool aplastada = reason == Plant.DieReason.Crash || reason == Plant.DieReason.CrashInWater || reason == Plant.DieReason.Wheel;
            bool matada = aplastada || reason == Plant.DieReason.ByFreeze || reason == Plant.DieReason.BySteal
                || (reason == Plant.DieReason.Default && (__instance.thePlantHealth <= 0 || actuando > 0));
#if PRUEBA
            if (!matada) { var fs = new IntPtr[60]; int nf = RtlCaptureStackBackTrace(0, 60, fs, IntPtr.Zero); MelonLogger.Msg($"[PRUEBA] SUELTA {__instance.thePlantType} razon={reason} vida={__instance.thePlantHealth} pila: " + string.Join(" < ", fs.Take(nf).Select(x => Quien(x.ToInt64())).Where(x => x.Length < 90 && !x.StartsWith("?")).Take(8))); }
#endif
            if (!matada) return true;
            if (__instance.thePlantHealth <= 0) { __instance.thePlantHealth = Math.Max(1, __instance.thePlantMaxHealth / 10); }
            if (aplastada) PreAplastar(__instance); else Destello(__instance);
            return false;
        }

#if PRUEBA
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ushort RtlCaptureStackBackTrace(uint a, uint b, IntPtr[] c, IntPtr d);
        public static int Vivas => vivas.Count;
        public static string Modo = "";
        /// Función del juego que contiene una dirección.
        static List<(long d, string n)> indice;
        public static string Quien(long dir)
        {
            if (indice == null)
            {
                indice = new List<(long, string)>();
                foreach (var t in AccessTools.GetTypesFromAssembly(typeof(Plant).Assembly))
                    foreach (var m in t.GetMethods(System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                    { try { long d = Direccion(m).ToInt64(); if (d != 0) indice.Add((d, t.Name + "." + m.Name)); } catch { } }
                indice.Sort((x, y) => x.d.CompareTo(y.d));
            }
            int lo = 0, hi = indice.Count - 1, k = -1;
            while (lo <= hi) { int mid = (lo + hi) / 2; if (indice[mid].d <= dir) { k = mid; lo = mid + 1; } else hi = mid - 1; }
            return k < 0 || dir - indice[k].d > 0x4000 ? "?" : indice[k].n + "+" + (dir - indice[k].d).ToString("x");
        }
#endif
    }
}
