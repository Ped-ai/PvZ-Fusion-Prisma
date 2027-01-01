using System;
using System.Collections.Generic;
using System.Linq;
using CustomizeLib.MelonLoader;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using InGameText = Il2CppCore.InGameText;

namespace PrismaPea
{
    /// Nivel propio: plantas arcoíris con habilidades, zombis grises.
    static class ModoArcoiris
    {
        public static int Nivel = -1;
        public const string Nombre = "Modo Arcoiris";

        class Estado { public Plant P; public List<(Habilidad h, int n)> Hab; public float[] Falta; public float Gris; }
        static readonly Dictionary<int, Estado> plantas = new Dictionary<int, Estado>();
        static readonly HashSet<PlantType> presentadas = new HashSet<PlantType>();
        static int tablero, vuelta;

        public static bool Activo => Nivel >= 0 && Board.Instance && GameAPP.theBoardType == Utils.CustomLevelType && GameAPP.theBoardLevel == Nivel;

        public static void Registrar(Sprite logo)
        {
            if (Nivel >= 0) return;
            Nivel = CustomCore.RegisterCustomLevel(new CustomLevelData
            {
                Name = () => Nombre,
                Logo = logo,
                SceneType = SceneType.Day,
                BgmType = MusicType.Day,
                RowCount = 5,
                NeedSelectCard = true,
                Sun = () => 300,
                WaveCount = () => 20,
                PostBoard = _ => Zombis.Sortear(),
                ZombieHealthRate = () => (int)Zombis.VidaInicio,
                ZombieList = Zombis.Lista
            });
        }

        public static void Tick()
        {
            if (!Activo) { if (tablero != 0) { tablero = 0; plantas.Clear(); presentadas.Clear(); Jefe.Reiniciar(); Entrada.Quitar(); } return; }
            int id = Board.Instance.GetInstanceID();
            if (id != tablero) { tablero = id; plantas.Clear(); presentadas.Clear(); Jefe.Reiniciar(); Entrada.Empezar(); }
            Entrada.Tick();
            if (GameAPP.theGameStatus != GameStatus.InGame) return;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            Zombis.SubirVida(Board.Instance);
            try { Jefe.Tick(Board.Instance, dt); } catch (Exception x) { MelonLogger.Error("Jefe: " + x); }
            foreach (var kv in plantas.ToList())
            {
                var e = kv.Value;
                if (!e.P || e.P.dying) { plantas.Remove(kv.Key); continue; }
                if (e.Gris > 0)
                {
                    if ((e.Gris -= dt) > 0) continue; // sin color no hay habilidad
                    Pintor.Gris.Quitar(e.P.gameObject);
                }
                for (int i = 0; i < e.Hab.Count; i++)
                {
                    if ((e.Falta[i] -= dt) > 0) continue;
                    var (h, n) = e.Hab[i];
                    try
                    {
                        bool ok = h.Usar(e.P, n);
                        e.Falta[i] = ok ? h.Cada : 1f; // sin objetivo: reintenta en un segundo
#if PRUEBA
                        Prueba.Uso(h, ok);
#endif
                    }
                    catch (Exception x)
                    {
                        e.Falta[i] = h.Cada;
                        MelonLogger.Error($"Habilidad '{h.Nombre}' de {(int)e.P.thePlantType}: {x}");
                    }
                }
            }
        }

        // Tras las animaciones del juego. Los nuevos se pintan al instante; el resto se repasa por turnos
        // porque el juego cambia sprites sobre la marcha (nuez rota, brazo caído, casco abollado...).
        public static void Colorear()
        {
            if (!Activo) { if (vistos.Count > 0) { vistos.Clear(); Pintor.Arcoiris.Olvidar(); Pintor.Gris.Olvidar(); } return; }
            vuelta = (vuelta + 1) % 10;
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            foreach (var p in Lawnf.GetAllPlants())
            {
                if (!p || p.thePlantType == Guardian.Tipo || p.thePlantType == ParaplantaPatapum.Tipo || Paraplantas.Es(p.thePlantType)) continue; // fusión normal: conserva su aspecto
                int id = p.GetInstanceID();
                if (Toca(id) && !Pintor.Arcoiris.Pintar(p.gameObject, reloj)) vistos.Remove(id);
                if (!plantas.ContainsKey(id)) Alta(id, p);
            }
            foreach (var z in Board.Instance.zombieArray)
            {
                if (!z) continue;
                int id = z.GetInstanceID();
                if (Toca(id) && !Pintor.Gris.Pintar(z.gameObject, reloj)) vistos.Remove(id);
            }
            Pintor.Arcoiris.RepasarRebeldes(reloj);
            Pintor.Gris.RepasarRebeldes(reloj);
            foreach (var e in plantas.Values) if (e.Gris > 0 && e.P) Pintor.Gris.Pintar(e.P.gameObject, null, false);
            Jefe.Vestir();
            Cartas.Tick();
        }
        static readonly HashSet<int> vistos = new HashSet<int>();
        static bool Toca(int id) => vistos.Add(id) || (id & 0x7fffffff) / 2 % 10 == vuelta;

        public static IEnumerable<Plant> PlantasConColor() => plantas.Values.Where(e => e.P && !e.P.dying && e.Gris <= 0).Select(e => e.P);

        public static void QuitarColor(Plant p, float segundos) { if (plantas.TryGetValue(p.GetInstanceID(), out var e)) e.Gris = segundos; }

        public static void DevolverColor()
        {
            foreach (var e in plantas.Values) if (e.Gris > 0) { e.Gris = 0; if (e.P) Pintor.Gris.Quitar(e.P.gameObject); }
        }

        static void Alta(int id, Plant p)
        {
            var hab = Habilidades.De(p.thePlantType);
            plantas[id] = new Estado { P = p, Hab = hab, Falta = hab.Select(x => x.h.AlPlantar ? .2f : 3f).ToArray() };
            // La primera vez que sale cada planta, el juego explica qué hace.
            if (hab.Count > 0 && GameAPP.theGameStatus == GameStatus.InGame && presentadas.Add(p.thePlantType) && InGameText.Instance)
                InGameText.Instance.ShowText(string.Join("\n", hab.Select(x => x.h.Nombre + (x.n > 1 ? " x" + x.n : ""))), 4f, false);
        }
    }
}
