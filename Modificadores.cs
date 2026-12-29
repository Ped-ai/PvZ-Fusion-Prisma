using System;
using System.Collections.Generic;
using System.Linq;
using CustomizeLib.MelonLoader;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using InGameText = Il2CppCore.InGameText;

namespace PrismaPea
{
    /// Modificadores de la Muralla Eterna. Salen en la página de definitivas (强究词条) del menú de
    /// modificadores, donde se activan y desactivan, y entre los premios del modo Viaje;
    /// en los demás modos despiertan solos según el daño que lleva absorbido en la partida.
    static class Modificadores
    {
        // ---------- Ajustes ----------
        const int Reflejo = 3;            // devuelve el golpe multiplicado por esto
        const float CuraPorSegundo = .01f; // parte de su vida máxima
        const int CadaOnda = 3000, DanoOnda = 1800; // daño absorbido por onda y golpe de la onda
        const float RadioOnda = 4f;
        const float AtaqueAliadas = .5f;  // +50%
        const int CosteEnViaje = 5000;
        // -----------------------------

        public enum M { Espejo, Nucleo, Blindaje, Onda, Aliento, Renacer }

        // (nombre, qué hace, daño absorbido con el que despierta fuera del modo Viaje)
        static readonly (string nombre, string que, int despierta)[] Lista =
        {
            ("Espejo de obsidiana", $"devuelve cada golpe multiplicado por {Reflejo}", 3000),
            ("Nucleo regenerador", "recupera un 1% de su vida por segundo", 7000),
            ("Blindaje doble", "recibe la mitad de cada golpe", 12000),
            ("Onda sismica", $"cada {CadaOnda} de golpes absorbidos sacude a los zombis cercanos: {DanoOnda} y los empuja", 18000),
            ("Aliento eterno", "las demas plantas atacan un 50% mas fuerte", 25000),
            ("Renacer", "una vez por partida, al caer vuelve con media vida", 33000)
        };

        static readonly int[] ids = new int[Lista.Length];
        static readonly bool[] antes = new bool[Lista.Length];
        static readonly Dictionary<IntPtr, (Zombie z, int d)> devolver = new Dictionary<IntPtr, (Zombie, int)>();
        static readonly HashSet<int> alentadas = new HashSet<int>();
        static int tablero, absorbido, onda;
        static float reloj;
        static bool renacida, viaje;

        public static string Almanaque => string.Join("\n", Lista.Select(x => $"<color=#3D1400>{x.nombre}:</color> <color=red>{x.que}</color>"));

        public static void Registrar()
        {
            for (int i = 0; i < Lista.Length; i++)
                ids[i] = CustomCore.RegisterCustomBuff($"{Lista[i].nombre}:\n◆<color=red>Muralla Eterna</color>: {Lista[i].que}", BuffType.UltimateBuff, () => Guardian.HayMuralla, CosteEnViaje, Guardian.Tipo, 1, default(BuffBgType));
        }

        public static bool Tiene(M m) => Lawnf.TravelUltimate((UltiBuff)ids[(int)m]) || (!viaje && absorbido >= Lista[(int)m].despierta);

        /// CustomizeLib solo añade a los premios del modo Viaje los modificadores normales, no los de definitivas.
        [HarmonyPatch(typeof(TravelMgr), nameof(TravelMgr.GetUltiBuffPool))]
        static class EnLosPremios
        {
            [HarmonyPostfix]
            static void Post(TravelMgr __instance, Il2CppSystem.Collections.Generic.List<UltiBuff> __result)
            {
                if (__result == null || !Guardian.HayMuralla) return;
                foreach (var i in ids) if (!__instance.data.ultiBuffs.Contains((UltiBuff)i) && !__result.Contains((UltiBuff)i)) __result.Add((UltiBuff)i);
            }
        }

        /// El juego busca la planta de cada carta en su propia lista, donde estas no están; la pone CustomizeLib después.
        [HarmonyPatch(typeof(TravelBuffOptionButton), nameof(TravelBuffOptionButton.SetPlant), new Type[] { })]
        static class SinBuscarPlanta
        {
            [HarmonyPrefix]
            static bool Pre(TravelBuffOptionButton __instance)
            {
                try { var t = __instance.TryGetTypeAndID(); return t.Item1 != BuffType.UltimateBuff || Array.IndexOf(ids, t.Item2) < 0; }
                catch (InvalidOperationException) { return true; } // carta aún sin modificador
            }
        }

        /// La nuez es más alta que las demás plantas: se encoge para que no tape la carta de arriba.
        [HarmonyPatch(typeof(TravelBuffOptionButton), nameof(TravelBuffOptionButton.SetPlant), new[] { typeof(PlantType) })]
        static class EnSuHueco
        {
            [HarmonyPostfix]
            static void Post(TravelBuffOptionButton __instance, PlantType thePlantType)
            {
                if (thePlantType != Guardian.Tipo || !__instance.show) return;
                var t = __instance.show.transform;
                t.localScale *= .68f;
            }
        }

        /// Lo que de verdad pierde la muralla con un golpe. El reflejo y la onda se guardan para
        /// el siguiente cuadro: aquí el zombi todavía está en mitad de su ataque.
        public static int Golpe(int d, IDamageMaker de)
        {
            absorbido += d;
            if (Tiene(M.Espejo))
            {
                var z = de?.TryCast<Zombie>();
                if (z && !z.isMindControlled) devolver[z.Pointer] = (z, Math.Min(1000000, d * Reflejo + (devolver.TryGetValue(z.Pointer, out var v) ? v.d : 0)));
            }
            if (Tiene(M.Onda)) onda += d;
            return Tiene(M.Blindaje) ? (d + 1) / 2 : d;
        }

        /// true si la muralla se levanta en lugar de morir.
        public static bool Renace(Plant g)
        {
            if (renacida || !Tiene(M.Renacer)) return false;
            renacida = true;
            g.thePlantHealth = Math.Max(1, g.thePlantMaxHealth / 2);
            onda = Math.Max(onda, CadaOnda);
            Texto("Muralla Eterna: renace!");
            return true;
        }

        static void Texto(string s) { if (InGameText.Instance) InGameText.Instance.ShowText(s, 4f, false); }

        public static void Tick(List<Plant> murallas)
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero)
            {
                tablero = id; absorbido = onda = 0; reloj = 0; renacida = false;
                devolver.Clear(); alentadas.Clear(); Array.Clear(antes, 0, antes.Length);
                viaje = b && (Lawnf.IsTravelLevel(GameAPP.theBoardType, GameAPP.theBoardLevel) || Lawnf.WithTravelBuff(GameAPP.theBoardType, GameAPP.theBoardLevel));
            }
            if (!b || GameAPP.theGameStatus != GameStatus.InGame) return;
            var g = murallas.FirstOrDefault(p => p);
            Alentar(g && Tiene(M.Aliento));
            if (!g) { devolver.Clear(); onda = 0; return; }

            for (int i = 0; i < antes.Length; i++)
                if (!antes[i] && Tiene((M)i))
                {
                    antes[i] = true;
                    if (!viaje) Texto($"Muralla Eterna +{antes.Count(x => x)}: {Lista[i].nombre}\n{Lista[i].que}");
                }

            if (devolver.Count > 0)
            {
                var pendientes = devolver.Values.ToList();
                devolver.Clear();
                foreach (var (z, d) in pendientes) Dano(g, z, d);
            }
            if (onda >= CadaOnda)
            {
                onda %= CadaOnda;
                foreach (var m in murallas) if (m) Sacudir(m);
            }
            if ((reloj += Time.deltaTime) >= 1f)
            {
                reloj = 0;
                if (Tiene(M.Nucleo))
                    foreach (var m in murallas)
                        if (m && m.thePlantHealth < m.thePlantMaxHealth)
                        {
                            m.thePlantHealth = Math.Min(m.thePlantMaxHealth, m.thePlantHealth + (int)(m.thePlantMaxHealth * CuraPorSegundo));
                            m.ReplaceSprite();
                            m.UpdateText();
                        }
            }
        }

        static void Dano(Plant g, Zombie z, int d)
        {
            if (z && z.theHealth > 0) z.TakeDamage(d, g.Cast<IDamageMaker>(), DamageType.Normal, Guardian.Tipo, false);
        }

        static void Sacudir(Plant g)
        {
            var cerca = new List<Zombie>();
            foreach (var z in Board.Instance.zombieArray)
                if (z && !z.isMindControlled && z.theHealth > 0 && ((Vector2)(z.transform.position - g.transform.position)).magnitude <= RadioOnda) cerca.Add(z);
            foreach (var z in cerca) { Dano(g, z, DanoOnda); if (z && z.theHealth > 0 && !Jefe.Es(z)) z.KnockBack(1f); }
            var pm = ParticleManager.GetOrCreate(Board.Instance.transform);
            if (pm) pm.SetParticle(ParticleType.ShockWave, (Vector2)g.transform.position + new Vector2(0, .3f), g.thePlantRow);
            GameAPP.PlaySound(SoundType.GargantuarThump, .5f, 1f);
            ScreenShake.TriggerShake(.15f);
        }

        /// Usa el multiplicador de ataque del propio juego; se retira si la muralla cae.
        static void Alentar(bool si)
        {
            if (!si && alentadas.Count == 0) return;
            foreach (var p in Lawnf.GetAllPlants())
            {
                if (!p || p.dying || p.thePlantType == Guardian.Tipo) continue;
                int id = p.GetInstanceID();
                if (si ? alentadas.Add(id) : alentadas.Contains(id))
                    p.ModifyDamage(PlantDamageAdder.HoverGarden, si ? AtaqueAliadas : 0f, false, new Il2CppSystem.Nullable<float>(1000f)); // casilla distinta de la de Noche del Apocalipsis; el máximo no puede ir vacío
            }
            if (!si) alentadas.Clear();
        }

#if PRUEBA
        public static int[] Ids => ids;
        public static string Estado => $"viaje={viaje} absorbido={absorbido} activos=" + string.Join(",", Enum.GetValues(typeof(M)).Cast<M>().Where(Tiene));
#endif
    }
}
