// ShowMe phone inbox: a Cloudflare Worker on YOUR OWN free Cloudflare account.
// The phone page locks each note with a key that is only in the link's #part (never sent to the worker),
// so the worker only ever stores sealed notes it cannot read. Notes wait at most 3 days.
// Setup: Cloudflare dashboard -> Workers -> Create -> paste this file -> add a KV namespace binding named NOTES -> Deploy.
export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    const cors = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "content-type" };
    if (req.method === "OPTIONS") return new Response(null, { headers: cors });
    const box = url.searchParams.get("box") || "";
    if (url.pathname === "/send" && req.method === "POST") {
      if (!/^[0-9a-f]{32}$/.test(box)) return new Response("bad box", { status: 400, headers: cors });
      const note = (await req.text()).trim();
      if (!/^[A-Za-z0-9_-]{60,20000}$/.test(note)) return new Response("bad note", { status: 400, headers: cors });
      await env.NOTES.put(box + ":" + Date.now() + ":" + Math.random().toString(36).slice(2), note, { expirationTtl: 259200 });
      return new Response("ok", { headers: cors });
    }
    if (url.pathname === "/take") {
      if (!/^[0-9a-f]{32}$/.test(box)) return Response.json({ notes: [] });
      const list = await env.NOTES.list({ prefix: box + ":" });
      const notes = [];
      for (const k of list.keys) { const v = await env.NOTES.get(k.name); if (v) notes.push(v); await env.NOTES.delete(k.name); }
      return Response.json({ notes });
    }
    return new Response(PAGE, { headers: { "content-type": "text/html; charset=utf-8" } });
  }
};
const PAGE = `<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>ShowMe inbox</title>
<style>body{margin:0;font:16px system-ui,sans-serif;background:#07080A;color:#E8EAED;display:grid;place-items:center;min-height:100vh}
main{width:min(92vw,520px)}h1{font-size:20px;margin:0 0 4px}p{color:#9AA0A8;margin:0 0 16px;font-size:14px}
textarea{width:100%;box-sizing:border-box;min-height:140px;background:#0C0E11;color:#E8EAED;border:1px solid #2A3038;border-radius:12px;padding:12px;font:inherit}
button{margin-top:12px;background:#FF6A13;color:#0B0B0B;border:0;border-radius:10px;padding:12px 18px;font:600 16px system-ui;width:100%}#s{margin-top:10px;color:#2FD39A;font-size:14px;min-height:20px}</style></head>
<body><main><h1>Send to ShowMe</h1><p>The note is locked on this phone before it leaves. Only your PC can open it.</p>
<textarea id="t" placeholder="Remind me to call the bank at 5"></textarea><button id="b">Send to my PC</button><div id="s"></div></main>
<script>
const b64=u=>{u=u.replace(/-/g,"+").replace(/_/g,"/");while(u.length%4)u+="=";return Uint8Array.from(atob(u),c=>c.charCodeAt(0))};
const enc=a=>btoa(String.fromCharCode(...a)).replace(/\\+/g,"-").replace(/\\//g,"_").replace(/=+$/,"");
async function keys(p){const b=b64(p),sec=b.slice(16),h=async x=>new Uint8Array(await crypto.subtle.digest("SHA-256",new Uint8Array([...sec,...new TextEncoder().encode(x)])));
 return{box:[...b.slice(0,16)].map(x=>x.toString(16).padStart(2,"0")).join(""),enc:await h("enc"),mac:await h("mac")}}
async function seal(text,p){const k=await keys(p),iv=crypto.getRandomValues(new Uint8Array(16));
 const ek=await crypto.subtle.importKey("raw",k.enc,{name:"AES-CBC"},false,["encrypt"]);const c=new Uint8Array(await crypto.subtle.encrypt({name:"AES-CBC",iv},ek,new TextEncoder().encode(text)));
 const body=new Uint8Array([...iv,...c]);const mk=await crypto.subtle.importKey("raw",k.mac,{name:"HMAC",hash:"SHA-256"},false,["sign"]);const tag=new Uint8Array(await crypto.subtle.sign("HMAC",mk,body));
 return{box:k.box,note:enc(new Uint8Array([...body,...tag]))}}
const pair=location.hash.slice(1);if(pair.length<60){document.getElementById("s").textContent="Open the pairing link from ShowMe on this phone first.";}
document.getElementById("b").onclick=async()=>{const t=document.getElementById("t").value.trim();if(!t||pair.length<60)return;const s=await seal(t,pair);
 const r=await fetch("/send?box="+s.box,{method:"POST",body:s.note});document.getElementById("s").textContent=r.ok?"Sent. It shows on your PC within 30 seconds.":"Could not send.";if(r.ok)document.getElementById("t").value=""};
</script></body></html>`;
