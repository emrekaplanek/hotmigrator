import fs from 'node:fs'
import {DatabaseSync} from 'node:sqlite'
import {execFileSync} from 'node:child_process'
import {createHash} from 'node:crypto'
import sharp from 'sharp'
import {root} from './storage.mjs'
import {worker} from './worker.mjs'
const job=worker(root)
try {
  job.finish(await run())
} catch(e) {
  job.finish(e.message.startsWith('STOP ')?'HTTP '+e.message.split(' ')[1]:'error')
  throw e
}
async function run(){
fs.mkdirSync(root+'/public',{recursive:true})
process.chdir(root)
const db=new DatabaseSync('photos.sqlite')
db.exec('PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS photos(url TEXT PRIMARY KEY,path TEXT,error TEXT); CREATE TABLE IF NOT EXISTS links(variant_id TEXT,position INTEGER,url TEXT,PRIMARY KEY(variant_id,position));')
const rows=execFileSync('docker',['exec','hotmigrator-db-1','psql','-XAt','-U','hotmigrator','-c',"select variant_id,i,u from catalog_variants,jsonb_array_elements_text(catalog->'images') with ordinality as t(u,i) order by variant_id,i"],{encoding:'utf8',maxBuffer:32e6}).trim().split(/\r?\n/)
const add=db.prepare('insert or ignore into photos(url) values(?)')
const link=db.prepare('insert into links values(?,?,?)')
db.exec('BEGIN IMMEDIATE; DELETE FROM links')
for(const row of rows){
 const [id,i,u]=row.split('|')
 if(!/^https:\/\/findmyhw\.com\/media\/images\/[\w-]+\/[\w-]+\.webp$/.test(u)) throw Error('Unexpected URL')
 add.run(u); link.run(id,+i,u)
}
db.exec('COMMIT')
const hash=b=>createHash('sha256').update(b).digest('hex')
const update=db.prepare('update photos set path=?,error=? where url=?')
const all=db.prepare('select * from photos where url in (select url from links)').all()
function report(){
 const stats=db.prepare('select count(*) total,count(path) ready,count(distinct path) files,count(error) failed from photos where url in (select url from links)').get()
 fs.writeFileSync('status.tmp',JSON.stringify({...stats,time:new Date()}))
 fs.renameSync('status.tmp','public/status.json')
}
report()
let failures=0,n=0,next=0,fatal=null
const retry=process.argv.includes('--retry')
async function consume(){
try {
while(next<all.length && !fatal && !job.paused()){
 const {url,path,error}=all[next++]
 if(retry && !error) continue
 if(path && fs.existsSync('public'+path) && hash(fs.readFileSync('public'+path))===path.slice(1,-5)) continue
 let b
 try{
  const r=await fetch(url,{redirect:'manual',signal:AbortSignal.timeout(25000)})
  if([401,403,429,503].includes(r.status)||r.headers.has('retry-after')||r.status>=300&&r.status<400) {
   await r.body?.cancel()
   throw Error('STOP '+r.status+' '+r.headers.get('retry-after'))
  }
  if(r.status!==200 || r.headers.get('content-type')!=='image/webp') {
   await r.body?.cancel()
   throw Error('HTTP '+r.status)
  }
  const parts=[]
  let size=0
  for await(const chunk of r.body){
   if((size+=chunk.length)>12582912) throw Error('oversized')
   parts.push(chunk)
  }
  b=Buffer.concat(parts)
  if(b.toString('ascii',8,12)!=='WEBP'||b.readUInt32LE(4)+8!==size) throw Error('invalid')
  await sharp(b,{limitInputPixels:24000000,failOn:'warning'}).stats()
 }catch(e){
  update.run(null,e.message,url); report()
  if(e.message.startsWith('STOP')||++failures>=5) throw e
  continue
 }
 failures=0
 const p='/'+hash(b)+'.webp'
 if(!fs.existsSync('public'+p)||hash(fs.readFileSync('public'+p))!==hash(b)){
  fs.writeFileSync('photo.tmp',b);fs.renameSync('photo.tmp','public'+p)
 }
 update.run(p,null,url)
 if(n++%5===0) report()
}
} catch(e) { fatal ??= e }
}
// Drain in-flight requests before releasing the worker lock or publishing a stop.
await Promise.all(Array.from({length:20},consume))
report()
db.close()
if(fatal) throw fatal
return job.paused() ? 'paused' : 'finished'
}
