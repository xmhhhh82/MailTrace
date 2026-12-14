// Cloudflare Worker in ES module format. Bind a D1 database as DB and a secret KEY.
const enc=new TextEncoder();
const bad=()=>new Response(null,{status:404});
const decode=s=>Uint8Array.from(s.match(/../g),h=>parseInt(h,16));
const gif=Uint8Array.from(atob('R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'),c=>c.charCodeAt(0));
async function clean(env){
  await env.DB.prepare("DELETE FROM opens WHERE opened < ?").bind(new Date(Date.now()-2592000000).toISOString()).run();
}
export default {
  async scheduled(event,env,ctx){ctx.waitUntil(clean(env));},
  async fetch(req,env,ctx){
    const path=new URL(req.url).pathname;
    if(!env.DB || !/^[A-Za-z0-9_-]{32,128}$/.test(env.KEY||''))return new Response(null,{status:503});
    if(path==='/poll'&&req.method==='POST'){
      if(req.headers.get('Authorization')!=='Bearer '+env.KEY)return bad();
      if(Number(req.headers.get('Content-Length'))>4500)return bad();
      let ids;
      try{ids=await req.json();}catch{return bad();}
      if(!Array.isArray(ids)||ids.length>60||ids.some(id=>typeof id!=='string'||!/^[0-9a-f]{40}$/.test(id)))return bad();
      let records={};
      if(!ids.length){
        await env.DB.prepare("CREATE TABLE IF NOT EXISTS opens (id TEXT PRIMARY KEY, opened TEXT NOT NULL)").run();
        await clean(env);
      }else{
        const sql="SELECT id,opened FROM opens WHERE id IN ("+ids.map(()=>'?').join(',')+") AND opened >= ?";
        const {results}=await env.DB.prepare(sql).bind(...ids,new Date(Date.now()-2592000000).toISOString()).all();
        for(const row of results)records[row.id]=row.opened;
      }
      return Response.json(records,{headers:{'X-MailTrace':'1','Cache-Control':'private, no-store'}});
    }
    const m=/^\/i\/([a-f0-9]{40})-([a-f0-9]{64})\.gif$/.exec(path);
    if(req.method!=='GET'||!m)return bad();
    const h=await crypto.subtle.importKey('raw',enc.encode(env.KEY),{name:'HMAC',hash:'SHA-256'},false,['verify']);
    if(!await crypto.subtle.verify('HMAC',h,decode(m[2]),enc.encode(m[1])))return bad();
    await env.DB.prepare("INSERT OR IGNORE INTO opens (id,opened) VALUES (?,?)").bind(m[1],new Date().toISOString()).run();
    return new Response(gif,{headers:{'Content-Type':'image/gif','Cache-Control':'private, no-store','X-Content-Type-Options':'nosniff'}});
  }
};
