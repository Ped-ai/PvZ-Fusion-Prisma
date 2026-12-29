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
    /// Hermano de fuego de los zombis de garras de hielo y de obsidiana: mismo cuerpo y pinzas, con la nuez
    /// cascarrabias de fuego. Inmune al fuego, débil al hielo y acelera con el tiempo.
    static class GarrasFuego
    {
        // ---------- Ajustes ----------
        public const int Id = 7791, Vida = 1500, VidaNuez = 1100, Dano = 1000;
        const int DanoLlamarada = 300;  // al romperse la nuez, a las plantas de alrededor
        const float SegundosAcelerar = 20f, VelocidadMaxima = 2f; // llega a x2 en ese tiempo
        const float TamanoNuez = 3.4f;
        const float DistanciaFusion = 1.5f; // una casilla mide 1.35; también vale la fila de al lado
        const int CadaOleadas = 5;      // en Viaje sale uno cada tantas oleadas
        // -----------------------------
        public const string Nombre = "Zombi de Garras de Fuego";
        public static readonly ZombieType Tipo = (ZombieType)Id;
        public static bool Es(Zombie z) => z && z.theZombieType == Tipo;

        static GameObject modelo;
        static Sprite retrato;
        class Estado { public Zombie Z; public int Nuez = 1; public float Edad, Rapidez; public bool SinNuez; }
        static readonly Dictionary<IntPtr, Estado> vivos = new Dictionary<IntPtr, Estado>();
        static readonly System.Random Azar = new System.Random();
        static int tablero, oleada;

        public static void Iniciar() => CustomCore.AddZombieAlmanacStrings(Id, Nombre,
            "Lleva una nuez cascarrabias en llamas y dos pinzas al rojo vivo.\n\n" +
            $"<color=#3D1400>Ataque:</color> <color=red>{Dano}</color>\n" +
            $"<color=#3D1400>Vida:</color> <color=red>{Vida} + {VidaNuez} de la nuez</color>\n" +
            "<color=#3D1400>Fuego:</color> <color=red>inmune a las llamas; la seta congelada le quita un tercio de la vida; acelera con el tiempo</color>\n" +
            $"<color=#3D1400>Llamarada:</color> <color=red>al romperse la nuez quema con {DanoLlamarada} a las plantas de alrededor</color>\n" +
            "<color=#3D1400>Fusión:</color> <color=red>cerca de uno de garras de hielo, los dos desaparecen en una nube y sale uno de garras de obsidiana</color>\n" +
            $"<color=#3D1400>Aparece:</color> <color=red>en Viaje y Purgatorio, uno cada {CadaOleadas} oleadas</color>\n\n" +
            "Le dicen que parece un cangrejo. Nadie se lo ha dicho dos veces.");

        public static void CrearModelo(ResourcesManager rm, Transform almacen)
        {
            // El mismo cuerpo que los de garras de hielo y de obsidiana.
            var m = Object.Instantiate(rm.zombiePrefabs[ZombieType.ObsidianClawZombie], almacen);
            m.name = "GarrasFuegoPrefab";
            m.tag = "Zombie";
            m.layer = LayerMask.NameToLayer("Zombie");
            m.GetComponent<Zombie>().theZombieType = Tipo;
            Transform casco = null;
            foreach (var r in m.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "tnf1") casco = r.transform;
                if (n.StartsWith("tnf")) r.sprite = null;                         // la nuez de obsidiana
                else if (n is "Out1" or "inner1") Pintor.Fuego.PintarPieza(r);    // las pinzas
                else if (n == "Zombie_polevaulter_body1_1" || n.Contains("arm_upper")) Pintor.Rojizo.PintarPieza(r); // camisa y mangas
            }
            var nuez = rm.zombiePrefabs[ZombieType.TallFireNutZombie].transform.Find("Zombie_head/tallHead");
            if (casco && nuez)
            {
                // Va dentro del casco: si el juego lo tira o lo quita, se va con él.
                var c = Object.Instantiate(nuez.gameObject, casco).transform;
                c.name = Nuez;
                c.localPosition = new Vector3(0, -.4f, 0);
                c.localRotation = Quaternion.identity;
                c.localScale = new Vector3(TamanoNuez, TamanoNuez, 1);
                foreach (var r in c.GetComponentsInChildren<SpriteRenderer>(true)) { r.sortingLayerID = casco.GetComponent<SpriteRenderer>().sortingLayerID; r.sortingOrder += 17; }
            }
            else MelonLogger.Warning("Garras de fuego: falta la nuez");
            modelo = m;
            retrato = Pintor.Carta(Id);
        }

        const string Nuez = "NuezFuego";

        /// Nuez entera, agrietada o rota (1, 2 o 3), según lo que le quede.
        static void Aspecto(Zombie z, int estado)
        {
            foreach (var t in z.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != Nuez) continue;
                var h = t.Find("head");
                if (!h) return;
                h.GetComponent<SpriteRenderer>().enabled = estado == 1;
                foreach (var (n, e) in new[] { ("eyebrow1", 1), ("tnf2", 2), ("tnf3", 3) }) { var q = h.Find(n); if (q) q.gameObject.SetActive(estado == e); }
                return;
            }
        }

        // ---------- Carácter de fuego (el cuerpo es el del zombi de hielo) ----------
        [HarmonyPatch(typeof(Zombie), nameof(Zombie.SetJalaed))]
        static class SinPirogenico { [HarmonyPrefix] static bool Pre(Zombie __instance) => !Es(__instance); }
        [HarmonyPatch(typeof(Zombie), nameof(Zombie.TakeDamage))]
        static class SinJalapeno { [HarmonyPrefix] static bool Pre(Zombie __instance, PlantType __3) => __3 != PlantType.Jalapeno || !Es(__instance); }
        [HarmonyPatch(typeof(IceZombie), nameof(IceZombie.SetFreeze))]
        static class DebilAlHielo
        {
            [HarmonyPrefix]
            static bool Pre(IceZombie __instance)
            {
                if (!Es(__instance)) return true;
                // Como el infernal: la congelación le arranca un tercio de la vida.
                __instance.TakeDamage((Vida + VidaNuez) / 3, null, DamageType.Normal, PlantType.IceShroom, false);
                return false;
            }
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
            if (d != null && !d.ContainsKey(Tipo)) d.Add(Tipo, new ZombieDataManager.ZombieData { theZombieType = Tipo, theMaxHealth = Vida, theFirstArmorMaxHealth = VidaNuez, theAttackDamage = Dano });
        }
        [HarmonyPatch(typeof(ZombieDataManager), nameof(ZombieDataManager.LoadData))]
        static class AlCargarDatos { [HarmonyPostfix] static void Post() => Datos(); }

        public static bool Toca(int oleadas, LevelType modo, int nivel) => oleadas >= CadaOleadas && (Lawnf.IsTravelLevel(modo, nivel) || Purgatorio.Es(modo, nivel));

        public static void Tick()
        {
            var b = Board.Instance;
            int id = b ? b.GetInstanceID() : 0;
            if (id != tablero) { tablero = id; vivos.Clear(); oleada = b ? b.theWave : 0; }
            if (!b || GameAPP.theGameStatus != GameStatus.InGame) return;
            try
            {
                if (b.theWave != oleada)
                {
                    oleada = b.theWave;
                    if (oleada > 0 && oleada % CadaOleadas == 0 && Toca(b.theMaxWave, GameAPP.theBoardType, GameAPP.theBoardLevel)) CreateZombie.Instance.SetZombie(Azar.Next(b.rowNum), Tipo, 9.9f);
                }
                foreach (var z in b.zombieArray)
                    if (Es(z) && !z.isPreview && z.theHealth > 0 && !vivos.ContainsKey(z.Pointer)) vivos[z.Pointer] = new Estado { Z = z, Rapidez = z.uniqueSpeed };
                Fundir(b);
                foreach (var kv in vivos.ToList())
                {
                    var e = kv.Value; var z = e.Z;
                    if (!z) { vivos.Remove(kv.Key); continue; }
                    e.Edad += Time.deltaTime;
                    z.uniqueSpeed = e.Rapidez * Mathf.Lerp(1f, VelocidadMaxima, e.Edad / SegundosAcelerar);
                    if (e.SinNuez) continue;
                    if (z.theFirstArmorHealth <= 0) { e.SinNuez = true; Aspecto(z, 3); Llamarada(z); continue; } // la nuez es su cabeza: se queda, rota
                    int estado = z.theFirstArmorHealth * 3 > VidaNuez * 2 ? 1 : z.theFirstArmorHealth * 3 > VidaNuez ? 2 : 3;
                    if (estado != e.Nuez) { e.Nuez = estado; Aspecto(z, estado); }
                }
            }
            catch (Exception x) { MelonLogger.Error("Garras de fuego: " + x); }
        }

        /// Fuego + hielo = obsidiana, con la vida completa. Han de ser del mismo bando.
        static void Fundir(Board b)
        {
            if (vivos.Count == 0) return;
            var hielo = new List<Zombie>();
            foreach (var z in b.zombieArray) if (z && z.theZombieType == ZombieType.IceClawZombie && !z.isPreview && z.theHealth > 0) hielo.Add(z);
            if (hielo.Count == 0) return;
            foreach (var kv in vivos.ToList())
            {
                var f = kv.Value.Z;
                if (!f || f.theHealth <= 0) continue;
                float x = f.transform.position.x;
                var h = hielo.Where(q => q.isMindControlled == f.isMindControlled && Math.Abs(q.theZombieRow - f.theZombieRow) <= 1 && Math.Abs(q.transform.position.x - x) <= DistanciaFusion)
                    .OrderBy(q => Math.Abs(q.theZombieRow - f.theZombieRow)).ThenBy(q => Math.Abs(q.transform.position.x - x)).FirstOrDefault();
                if (!h) continue;
                hielo.Remove(h);
                vivos.Remove(kv.Key); // sin llamarada: no se rompe, se funde
                int fila = f.theZombieRow;
                x = (x + h.transform.position.x) / 2;
                // Primero nace el nuevo: así la oleada no se queda vacía ni un momento.
                var n = f.isMindControlled ? CreateZombie.Instance.SetZombieWithMindControl(fila, ZombieType.ObsidianClawZombie, x) : CreateZombie.Instance.SetZombie(fila, ZombieType.ObsidianClawZombie, x);
                if (!n) continue;
                f.Die(1); h.Die(1); // 1 = como atropellados por la podadora: revientan en una nube
            }
        }

        static void Llamarada(Zombie z)
        {
            var pm = ParticleManager.GetOrCreate(Board.Instance.transform);
            Vector2 c = z.transform.position;
            for (float x = -1.35f; x < 1.5f; x += 1.35f) if (pm) pm.SetParticle(ParticleType.FireCloud, c + new Vector2(x, .6f), z.theZombieRow);
            GameAPP.PlaySound(SoundType.Jalapeno, .4f, 1f);
            if (z.isMindControlled) return;
            foreach (var p in Lawnf.GetAllPlants().ToArray())
                if (p && !p.dying && Math.Abs(p.thePlantRow - z.theZombieRow) <= 1 && Math.Abs(p.transform.position.x - c.x) < 2.1f)
                    p.TakeDamage(DanoLlamarada, z.Cast<IDamageMaker>(), DamageType.Normal, PlantType.Nothing, false);
        }
    }
}
