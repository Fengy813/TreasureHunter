// 挖宝会计 · 线上选门样本库（Cloudflare Worker + KV）
// 部署: wrangler kv namespace create SAMPLES → 填 id 到 wrangler.toml → wrangler deploy
// 接口: POST /submit {userId, samples:[{tier,door,success}]}  GET /stats -> [{tier,door,succ,fail}]
export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    const cors = {
      "Access-Control-Allow-Origin": "*",
      "Access-Control-Allow-Headers": "content-type",
      "Access-Control-Allow-Methods": "GET,POST,OPTIONS",
    };
    if (req.method === "OPTIONS") return new Response(null, { headers: cors });

    if (url.pathname === "/submit" && req.method === "POST") {
      let body;
      try { body = await req.json(); } catch { return new Response("bad json", { status: 400, headers: cors }); }
      const samples = Array.isArray(body.samples) ? body.samples : [];
      let n = 0;
      for (const s of samples.slice(0, 500)) {
        if (!s || typeof s.tier !== "string" || ![1, 2, 3].includes(s.door)) continue;
        const key = `${s.tier}:${s.door}`;
        const cur = JSON.parse((await env.SAMPLES.get(key)) || '{"succ":0,"fail":0}');
        if (s.success) cur.succ++; else cur.fail++;
        await env.SAMPLES.put(key, JSON.stringify(cur));
        n++;
      }
      return new Response(JSON.stringify({ ok: true, accepted: n }), {
        headers: { ...cors, "content-type": "application/json" },
      });
    }

    if (url.pathname === "/stats") {
      const list = await env.SAMPLES.list();
      const out = [];
      for (const k of list.keys) {
        const v = JSON.parse((await env.SAMPLES.get(k.name)) || "{}");
        const [tier, door] = k.name.split(":");
        out.push({ tier, door: Number(door), succ: v.succ || 0, fail: v.fail || 0 });
      }
      return new Response(JSON.stringify(out), {
        headers: { ...cors, "content-type": "application/json" },
      });
    }

    return new Response("not found", { status: 404, headers: cors });
  },
};