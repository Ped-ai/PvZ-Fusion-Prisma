using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

namespace PrismaPea
{
    [HarmonyPatch(typeof(PeaShooter), nameof(PeaShooter.Shoot1))]
    static class Disparo
    {
        static readonly BulletType[] Elementos =
        {
            BulletType.Bullet_firePea_orange, // fuego
            BulletType.Bullet_snowPea,        // hielo
            BulletType.Bullet_pea_garlic,     // ajo
            BulletType.Bullet_ironPea         // hierro
        };
        static readonly System.Random Azar = new System.Random();

        [HarmonyPrefix]
        static bool Pre(PeaShooter __instance, ref Bullet __result)
        {
            if (__instance.thePlantType != Mod.Tipo) return true; // las demás plantas no cambian
            try
            {
                // attributeCount lo guarda el juego con la planta, así que la cuenta sobrevive al guardar.
                if (++__instance.attributeCount >= Mod.DisparosPorEstallido)
                {
                    __instance.attributeCount = 0;
                    __result = Estallido(__instance);
                }
                else __result = Lanzar(__instance, Elementos[Azar.Next(Elementos.Length)], __instance.thePlantRow, 0f);
            }
            catch (Exception e)
            {
                MelonLogger.Error("Fallo al disparar: " + e);
                return true;
            }
            return false;
        }

        static Bullet Estallido(Plant p)
        {
            Bullet primero = null;
            int filas = Board.Instance.rowNum;
            for (int f = p.thePlantRow - 1; f <= p.thePlantRow + 1; f++)
            {
                if (f < 0 || f >= filas) continue;
                for (int i = 0; i < Elementos.Length; i++)
                {
                    var b = Lanzar(p, Elementos[i], f, i * .35f);
                    if (f == p.thePlantRow && i == 0) primero = b;
                }
            }
            return primero;
        }

        static Bullet Lanzar(Plant p, BulletType tipo, int fila, float adelanto)
        {
            var o = p.shoot.position;
            float y = o.y;
            if (fila != p.thePlantRow) y += Mouse.Instance.GetBoxYFromRow(fila) - Mouse.Instance.GetBoxYFromRow(p.thePlantRow);
            var b = CreateBullet.Instance.SetBullet(o.x + .1f + adelanto, y, fila, tipo, BulletMoveWay.MoveRight, false);
            b.Damage = p.attackDamage;
            b.from = p;
            b.fromType = Mod.Tipo;
            return b;
        }
    }
}
