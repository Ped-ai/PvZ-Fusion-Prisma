using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using UnityEngine;

namespace PrismaPea
{
    class Habilidad
    {
        public PlantType De; public string Nombre; public float Cada; public bool AlPlantar;
        public Func<Plant, int, bool> Usar; // (planta, potencia) -> false si no había objetivo
    }

    static class Habilidades
    {
        static readonly List<Habilidad> Todas = new List<Habilidad>();
        static readonly Dictionary<PlantType, Habilidad> Base = new Dictionary<PlantType, Habilidad>();
        static readonly Dictionary<PlantType, List<(Habilidad h, int n)>> Reparto = new Dictionary<PlantType, List<(Habilidad, int)>>();
        static readonly System.Random Azar = new System.Random();

        static void H(PlantType t, string nombre, float cada, Func<Plant, int, bool> f, bool alPlantar = false)
        {
            var h = new Habilidad { De = t, Nombre = nombre, Cada = cada, Usar = f, AlPlantar = alPlantar };
            Todas.Add(h); Base[t] = h;
        }

        // ---------- Objetivos ----------
        static List<Zombie> Todos()
        {
            var l = new List<Zombie>();
            foreach (var z in Board.Instance.zombieArray)
                if (z && !z.isMindControlled && z.theHealth > 0 && z.transform.position.x < 10f) l.Add(z);
            return l;
        }
        static float Dist(Plant p, Zombie z) { Vector2 d = z.transform.position - p.transform.position; return d.magnitude; }
        static List<Zombie> Cerca(Plant p, int cuantos) => Todos().OrderBy(z => Dist(p, z)).Take(cuantos).ToList();
        static List<Zombie> Radio(Plant p, float r) => Todos().Where(z => Dist(p, z) <= r).ToList();
        static List<Zombie> Fila(Plant p, int margen = 0) => Todos().Where(z => Math.Abs(z.theZombieRow - p.thePlantRow) <= margen).ToList();
        static List<Zombie> Fuertes(int cuantos) => Todos().OrderByDescending(z => z.theHealth).Take(cuantos).ToList();
        static List<Zombie> AlAzar(int cuantos) => Todos().OrderBy(_ => Azar.Next()).Take(cuantos).ToList();
        static List<Plant> Plantas(Func<Plant, bool> f)
        {
            var l = new List<Plant>();
            foreach (var q in Lawnf.GetAllPlants()) if (q && !q.dying && f(q)) l.Add(q);
            return l;
        }
        static List<Plant> Vecinas(Plant p) => Plantas(q => Math.Abs(q.thePlantColumn - p.thePlantColumn) <= 1 && Math.Abs(q.thePlantRow - p.thePlantRow) <= 1);

        // ---------- Efectos ----------
        static bool Cada(List<Zombie> zs, Action<Zombie> f) { foreach (var z in zs) if (z) f(z); return zs.Count > 0; }
        static void Dano(Plant p, Zombie z, int d) => z.TakeDamage(d, p.Cast<IDamageMaker>(), DamageType.Normal, p.thePlantType, false);
        static bool Curar(List<Plant> ps, float v)
        {
            var heridas = ps.Where(q => q.thePlantHealth < q.thePlantMaxHealth).ToList();
            foreach (var q in heridas) q.Recover(v);
            return heridas.Count > 0;
        }
        static bool Balas(Plant p, int margen, int dano, params BulletType[] tipos)
        {
            if (Fila(p, margen).Count == 0) return false;
            Vector3 o = p.shoot ? p.shoot.position : p.transform.position + new Vector3(.3f, .5f);
            for (int f = p.thePlantRow - margen; f <= p.thePlantRow + margen; f++)
            {
                if (f < 0 || f >= Board.Instance.rowNum) continue;
                float y = o.y + Mouse.Instance.GetBoxYFromRow(f) - Mouse.Instance.GetBoxYFromRow(p.thePlantRow);
                for (int i = 0; i < tipos.Length; i++)
                {
                    var b = CreateBullet.Instance.SetBullet(o.x + .1f + i * .35f, y, f, tipos[i], BulletMoveWay.MoveRight, false);
                    b.Damage = dano; b.from = p; b.fromType = p.thePlantType;
                }
            }
            return true;
        }

        static Habilidades()
        {
            const BulletType pea = BulletType.Bullet_pea, hielo = BulletType.Bullet_snowPea, fuego = BulletType.Bullet_firePea_orange, ajo = BulletType.Bullet_pea_garlic, hierro = BulletType.Bullet_ironPea;
            H(PlantType.Peashooter, "Rafaga arcoiris: 5 guisantes distintos", 9, (p, n) => Balas(p, 0, 30 * n, pea, hielo, fuego, ajo, hierro));
            H(PlantType.SunFlower, "Destello: 50 soles", 14, (p, n) => { Board.Instance.GetSun(50 * n); return true; });
            H(PlantType.CherryBomb, "Brasas: incendia 3 filas", 14, (p, n) => Cada(Fila(p, 1), z => { Dano(p, z, 150 * n); z.SetEmbered(); }), true);
            H(PlantType.WallNut, "Coraza: gana 500 de escudo", 18, (p, n) => { p.GetShield(500 * n); return true; });
            H(PlantType.PotatoMine, "Metralla: 250 de golpe alrededor", 12, (p, n) => Cada(Radio(p, 2.2f), z => Dano(p, z, 250 * n)));
            H(PlantType.Chomper, "Mordisco: 400 al mas cercano y se cura", 12, (p, n) => { p.Recover(100 * n); return Cada(Cerca(p, 1), z => Dano(p, z, 400 * n)); });
            H(PlantType.SmallPuff, "Encoger: hace pequenito a un zombi", 15, (p, n) => Cada(AlAzar(20).Where(z => !Jefe.Es(z) && z.transform.localScale.y > .8f).Take(n).ToList(), z => z.BeSmall(.7f)));
            H(PlantType.FumeShroom, "Nube toxica: envenena su fila", 11, (p, n) => Cada(Fila(p), z => { z.SetPoison(6 + 3 * n); z.AddPoisonLevel(); }));
            H(PlantType.HypnoShroom, "Hipnosis: convierte al mas debil", 25, (p, n) => Cada(Todos().Where(z => z.theHealth <= 600 * n).OrderBy(z => z.theHealth).Take(1).ToList(), z => z.SetMindControl()));
            H(PlantType.ScaredyShroom, "Susto: su fila retrocede", 13, (p, n) => Cada(Fila(p), z => z.KnockBack(.7f * n)));
            H(PlantType.IceShroom, "Glaciacion: congela a todos", 20, (p, n) => Cada(Todos(), z => z.SetFreeze(3f + n)), true);
            H(PlantType.DoomShroom, "Apocalipsis: 600 a todos", 40, (p, n) => Cada(Todos(), z => Dano(p, z, 600 * n)), true);
            H(PlantType.LilyPad, "Manantial: cura a las vecinas", 10, (p, n) => Curar(Vecinas(p), 150 * n));
            H(PlantType.Squash, "Pisoton: 900 al mas fuerte", 18, (p, n) => Cada(Fuertes(1), z => Dano(p, z, 900 * n)), true);
            H(PlantType.ThreePeater, "Triple helada: hielo en 3 filas", 11, (p, n) => Balas(p, 1, 30 * n, hielo, hielo));
            H(PlantType.Tanglekelp, "Abrazo: 300 y atrapa al mas cercano", 14, (p, n) => Cada(Cerca(p, 1), z => { Dano(p, z, 300 * n); z.Buttered(5f, false); }), true);
            H(PlantType.Jalapeno, "Llamarada: 500 a su fila", 20, (p, n) => Cada(Fila(p), z => { Dano(p, z, 500 * n); z.SetJalaed(); }), true);
            H(PlantType.Caltrop, "Pinchos: 120 y frena a los que pisan cerca", 7, (p, n) => Cada(Radio(p, 1.5f), z => { Dano(p, z, 120 * n); z.SetCold(4f); }));
            H(PlantType.TorchWood, "Fuego triple: 3 guisantes de fuego", 9, (p, n) => Balas(p, 0, 50 * n, fuego, fuego, fuego));
            H(PlantType.SeaShroom, "Marea: enfria 3 filas", 12, (p, n) => Cada(Fila(p, 1), z => z.SetCold(5f + 2 * n)));
            H(PlantType.Plantern, "Luz calida: cura 60 a todas", 14, (p, n) => Curar(Plantas(q => true), 60 * n));
            H(PlantType.Cactus, "Lluvia de espinas: 4 pinchos", 9, (p, n) => Balas(p, 0, 45 * n, BulletType.Bullet_cactus, BulletType.Bullet_cactus, BulletType.Bullet_cactus, BulletType.Bullet_cactus));
            H(PlantType.Blover, "Vendaval: empuja a todos", 18, (p, n) => Cada(Todos(), z => z.KnockBack(.8f * n)), true);
            H(PlantType.StarFruit, "Constelacion: estrellas en 5 filas", 13, (p, n) => Balas(p, 2, 40 * n, BulletType.Bullet_star, BulletType.Bullet_star));
            H(PlantType.Pumpkin, "Muralla: 200 de escudo a las vecinas", 18, (p, n) => { foreach (var q in Vecinas(p)) q.GetShield(200 * n); return true; });
            H(PlantType.Magnetshroom, "Iman: 350 y frena al mas fuerte", 14, (p, n) => Cada(Fuertes(1), z => { Dano(p, z, 350 * n); z.SetCold(6f); }));
            H(PlantType.Cabbagepult, "Ensalada: 130 a los 3 mas cercanos", 9, (p, n) => Cada(Cerca(p, 3), z => Dano(p, z, 130 * n)));
            H(PlantType.Pot, "Tierra fertil: cura su fila", 12, (p, n) => Curar(Plantas(q => q.thePlantRow == p.thePlantRow), 120 * n));
            H(PlantType.Cornpult, "Mantequilla: paraliza a 2", 14, (p, n) => Cada(AlAzar(1 + n), z => z.Buttered(4f)));
            H(PlantType.Garlic, "Apestar: cambia de fila al mas cercano", 10, (p, n) => Cada(Cerca(p, n + 1).Where(z => !Jefe.Es(z)).Take(n).ToList(), z => z.Garliced()));
            H(PlantType.Umbrellaleaf, "Rebote: aparta a los cercanos", 9, (p, n) => Cada(Radio(p, 2.2f), z => { Dano(p, z, 60 * n); z.KnockBack(1f); }));
            H(PlantType.Marigold, "Propina: 50 monedas", 16, (p, n) => { Board.Instance.GetMoney(50 * n); return true; });
            H(PlantType.Melonpult, "Sandiazo: 200 al mas fuerte y a su fila", 13, (p, n) => { var f = Fuertes(1); return f.Count > 0 && Cada(Todos().Where(z => z.theZombieRow == f[0].theZombieRow).ToList(), z => Dano(p, z, 200 * n)); });
            H(PlantType.Shulkflower, "Levitar: 180 y empujon al mas fuerte", 12, (p, n) => Cada(Fuertes(1), z => { Dano(p, z, 180 * n); z.KnockBack(1.2f); }));
            H(PlantType.ElectricOnion, "Relampago: 110 a 5 al azar", 10, (p, n) => Cada(AlAzar(5), z => Dano(p, z, 110 * n)));
            H(PlantType.PineFurnace, "Horno: quema a los cercanos", 11, (p, n) => Cada(Radio(p, 3f), z => { Dano(p, z, 90 * n); z.SetEmbered(); }));
            H(PlantType.SpruceShooter, "Ventisca: 3 bolas heladas", 10, (p, n) => Balas(p, 0, 45 * n, hielo, hielo, hielo));
            H(PlantType.IceLotus, "Beso helado: congela 6 s al mas cercano", 12, (p, n) => Cada(Cerca(p, n), z => z.SetFreeze(6f)));
            H(PlantType.WaterAloes, "Savia: cura 400 a la mas herida", 11, (p, n) => Curar(Plantas(q => true).OrderBy(q => q.thePlantHealth / (float)Math.Max(1, q.thePlantMaxHealth)).Take(1).ToList(), 400 * n));
            H(PlantType.Bamboo, "Latigazo: 220 y empuja al primero de su fila", 9, (p, n) => Cada(Fila(p).OrderBy(z => z.transform.position.x).Take(1).ToList(), z => { Dano(p, z, 220 * n); z.KnockBack(.6f); }));
            H(PlantType.Thorns, "Espinas venenosas: envenena a 3", 10, (p, n) => Cada(Cerca(p, 3), z => { Dano(p, z, 50 * n); z.SetPoison(8f); z.AddPoisonLevel(); }));
            H(PlantType.TumbleSnow, "Alud: enfria y empuja su fila", 13, (p, n) => Cada(Fila(p), z => { Dano(p, z, 60 * n); z.SetCold(5f); z.KnockBack(.4f); }));
            H(PlantType.Swordshroom, "Tajo: 300 a los que tiene al lado", 8, (p, n) => Cada(Radio(p, 1.8f), z => Dano(p, z, 300 * n)));
            H(PlantType.Shieldshroom, "Egida: 80 de escudo a todas", 20, (p, n) => { foreach (var q in Plantas(q => true)) q.GetShield(80 * n); return true; });
            H(PlantType.Lichen, "Robavida: 150 al mas cercano y cura 150", 10, (p, n) => { bool ok = Cada(Cerca(p, 1), z => Dano(p, z, 150 * n)); if (ok) p.Recover(150 * n); return ok; });
            H(Mod.Tipo, "Gran prisma: los 4 elementos en 5 filas", 12, (p, n) => Balas(p, 2, 40 * n, fuego, hielo, ajo, hierro));
        }

        // Reparto: cada básica tiene la suya; una fusión hereda las de sus padres (repetida = más potencia).
        // Si dos plantas quedaran iguales, la segunda recibe una habilidad extra, así ninguna se repite.
        public static void Repartir()
        {
            if (Reparto.Count > 0) return;
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            BuscarPadres();
            var usadas = new HashSet<string>();
            var tipos = new List<PlantType>();
            foreach (var t in GameAPP.resourcesManager.allPlants) if (!tipos.Contains(t)) tipos.Add(t);
            foreach (var t in tipos.OrderBy(t => Base.ContainsKey(t) ? 0 : 1).ThenBy(t => (int)t))
            {
                var hojas = new List<Habilidad>();
                Hojas(t, hojas, 0);
                int semilla = Math.Abs((int)t);
                if (hojas.Count == 0) hojas.Add(Todas[semilla % Todas.Count]);
                var lista = hojas.GroupBy(h => h).Select(g => (h: g.Key, n: Math.Min(3, g.Count()))).OrderByDescending(x => x.n).Take(3).ToList();
                string k = Clave(lista);
                if (usadas.Contains(k))
                {
                    var fijas = lista.Take(2).ToList();
                    for (int i = 0; usadas.Contains(k) && i < Todas.Count * 3; i++)
                    {
                        var extra = Todas[(semilla * 7 + i) % Todas.Count];
                        if (fijas.Any(x => x.h == extra)) continue;
                        lista = fijas.Append((extra, 1 + i / Todas.Count)).ToList();
                        k = Clave(lista);
                    }
                }
                usadas.Add(k);
                Reparto[t] = lista;
            }
#if PRUEBA
            MelonLoader.MelonLogger.Msg($"[PRUEBA] plantas={Reparto.Count} combinaciones distintas={usadas.Count} con padres={Padres.Count} en {reloj.ElapsedMilliseconds} ms");
#endif
        }

        static readonly Dictionary<PlantType, (PlantType a, PlantType b)> Padres = new Dictionary<PlantType, (PlantType, PlantType)>();

        // El juego guarda las recetas en tuplas nativas que .NET no lee bien (y TryGetDisMix lo cierra),
        // así que se pregunta pareja por pareja. Se hace una sola vez, al entrar en el modo.
        static void BuscarPadres()
        {
            var tipos = new List<PlantType>();
            foreach (var t in GameAPP.resourcesManager.allPlants) tipos.Add(t);
            tipos.Sort();
            foreach (var a in tipos)
                foreach (var b in tipos)
                    if (MixData.TryGetMix(a, b, out var c) && c != a && c != b && !Padres.ContainsKey(c)) Padres[c] = (a, b);
        }

        static string Clave(List<(Habilidad h, int n)> l) => string.Join("+", l.Select(x => (int)x.h.De + "x" + x.n).OrderBy(x => x));

        static void Hojas(PlantType t, List<Habilidad> r, int nivel)
        {
            if (r.Count >= 8 || nivel > 6) return;
            if (Base.TryGetValue(t, out var h)) { r.Add(h); return; }
            if (!Padres.TryGetValue(t, out var d)) return;
            Hojas(d.a, r, nivel + 1);
            Hojas(d.b, r, nivel + 1);
        }

        public static bool EsArcoiris(PlantType t) => Base.ContainsKey(t);
        public static IEnumerable<PlantType> Elegibles() => Base.Keys.OrderBy(t => t == Mod.Tipo ? -1 : (int)t);

        public static List<(Habilidad h, int n)> De(PlantType t)
        {
            Repartir();
            return Reparto.TryGetValue(t, out var l) ? l : new List<(Habilidad, int)>();
        }
    }
}
