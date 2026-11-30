using System;
using System.Collections.Generic;
using UnityEngine;

namespace SodCoop
{
    internal static partial class Net
    {
        sealed class CrawlRig
        {
            public Transform hips, midriff, chest, head;
            public Transform[] ua = new Transform[2], la = new Transform[2], hand = new Transform[2], ul = new Transform[2], ll = new Transform[2], foot = new Transform[2];
            public float scale, phase;
            public bool ok;
        }

        static readonly Dictionary<IntPtr, CrawlRig> crawlRigs = new Dictionary<IntPtr, CrawlRig>();
        static bool crawlLogged;

        static CrawlRig CrawlRigFor(Transform model)
        {
            if (model == null) return null;
            CrawlRig r;
            if (crawlRigs.TryGetValue(model.Pointer, out r)) return r;
            r = new CrawlRig();
            crawlRigs[model.Pointer] = r;
            try
            {
                r.ul[0] = FindDeep(model, "UpperLegLeft"); r.ul[1] = FindDeep(model, "UpperLegRight");
                r.ll[0] = FindDeep(model, "LowerLegLeft"); r.ll[1] = FindDeep(model, "LowerLegRight");
                r.ua[0] = FindDeep(model, "UpperArmLeft"); r.ua[1] = FindDeep(model, "UpperArmRight");
                r.la[0] = FindDeep(model, "LowerArmLeft"); r.la[1] = FindDeep(model, "LowerArmRight");
                r.hand[0] = FindDeep(model, "HandLeft"); r.hand[1] = FindDeep(model, "HandRight");
                r.foot[0] = FootOf(r.ll[0]); r.foot[1] = FootOf(r.ll[1]);
                r.midriff = FindDeep(model, "Midriff");
                r.head = FindDeep(model, "Head");
                r.hips = r.ul[0] != null ? r.ul[0].parent : null;
                r.chest = r.ua[0] != null ? r.ua[0].parent : null;
                if (r.chest == r.midriff) r.chest = null;
                r.ok = r.hips != null && r.midriff != null && r.ul[1] != null && r.ll[0] != null && r.ll[1] != null && r.foot[0] != null && r.foot[1] != null
                    && r.ua[0] != null && r.ua[1] != null && r.la[0] != null && r.la[1] != null && r.hand[0] != null && r.hand[1] != null;
                if (r.ok)
                {
                    float leg = Vector3.Distance(r.ul[0].position, r.ll[0].position) + Vector3.Distance(r.ll[0].position, r.foot[0].position);
                    r.scale = leg / CrawlAnim.LegLength;
                }
                Plugin.L.LogInfo($"[CRAWL] кости аватара для ползания: {(r.ok ? "найдены" : "не все")}; таз '{(r.hips != null ? r.hips.name : "-")}', грудь '{(r.chest != null ? r.chest.name : "-")}', голова '{(r.head != null ? r.head.name : "-")}', масштаб {r.scale:F4}");
            }
            catch (Exception e) { r.ok = false; Plugin.L.LogWarning("[CRAWL] кости аватара: " + e.Message); }
            return r;
        }

        static Vector3 CrawlVec(int frame, float t, int slot)
        {
            int s = CrawlAnim.Stride, f0 = frame % CrawlAnim.Frames, f1 = (frame + 1) % CrawlAnim.Frames;
            int o = slot;
            var a = new Vector3(CrawlAnim.Data[f0 * s + o], CrawlAnim.Data[f0 * s + o + 1], CrawlAnim.Data[f0 * s + o + 2]);
            var b = new Vector3(CrawlAnim.Data[f1 * s + o], CrawlAnim.Data[f1 * s + o + 1], CrawlAnim.Data[f1 * s + o + 2]);
            return Vector3.Lerp(a, b, t);
        }

        static void CrawlAim(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null || child == null || dir.sqrMagnitude < 1e-6f) return;
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
        }

        static bool CrawlPose(float dt)
        {
            if (avatar == null || avatarModel == null) return false;
            var r = CrawlRigFor(avatarModel);
            if (r == null || !r.ok) return false;
            if (animSpeed > 0.15f) r.phase += dt * CrawlAnim.Fps * Mathf.Clamp(animSpeed / 0.8f, 0.4f, 1.6f);
            if (r.phase >= CrawlAnim.Frames) r.phase -= CrawlAnim.Frames * Mathf.Floor(r.phase / CrawlAnim.Frames);
            int f = (int)r.phase; float t = r.phase - f;
            var rot = avatar.transform.rotation;
            Func<int, Vector3> dir = i => (rot * CrawlVec(f, t, 3 + 3 * i)).normalized;

            Vector3 upT = dir(0), rightT = dir(16);
            Vector3 fwdT = Vector3.Cross(rightT, upT);
            Vector3 upC = r.midriff.position - r.hips.position, rightC = r.ul[1].position - r.ul[0].position;
            Vector3 fwdC = Vector3.Cross(rightC, upC);
            if (fwdT.sqrMagnitude > 1e-6f && fwdC.sqrMagnitude > 1e-6f && upC.sqrMagnitude > 1e-6f)
                r.hips.rotation = Quaternion.LookRotation(fwdT, upT) * Quaternion.Inverse(Quaternion.LookRotation(fwdC, upC)) * r.hips.rotation;

            if (r.chest != null) { CrawlAim(r.midriff, r.chest, dir(1)); if (r.head != null) CrawlAim(r.chest, r.head, dir(2)); }
            else if (r.head != null) CrawlAim(r.midriff, r.head, dir(1));

            for (int s = 0; s < 2; s++)
            {
                CrawlAim(r.ua[s], r.la[s], dir(s == 0 ? 4 : 7));
                CrawlAim(r.la[s], r.hand[s], dir(s == 0 ? 5 : 8));
                CrawlAim(r.ul[s], r.ll[s], dir(s == 0 ? 10 : 13));
                CrawlAim(r.ll[s], r.foot[s], dir(s == 0 ? 11 : 14));
            }

            Vector3 hp = CrawlVec(f, t, 0) * r.scale;
            Vector3 want = avatar.transform.position + rot * hp;
            avatarModel.position += want - r.hips.position;
            if (!crawlLogged) { crawlLogged = true; Plugin.L.LogInfo($"[CRAWL] аватар ползёт по анимации (кадров {CrawlAnim.Frames}), высота таза {hp.y:F2} м"); }
            return true;
        }
    }
}
