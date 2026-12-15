import { DatabaseSync } from 'node:sqlite'
import {createHash} from 'node:crypto'
import {root} from './storage.mjs'
const db = new DatabaseSync(root+'/photos.sqlite',{readOnly:true})
const base='http://127.0.0.1:8097'
const rows=db.prepare('select variant_id,position,url,path,error from links join photos using(url) order by variant_id,position').all()
if(process.argv.includes('--export')){
 for(const row of rows) console.log(JSON.stringify({...row,local:row.path && base+row.path}))
}else{
 const paths=new Set(rows.map(r=>r.path).filter(Boolean))
 console.log({links:rows.length,ready:rows.filter(r=>r.path).length,files:paths.size,failed:rows.filter(r=>r.error).length})
 const edges={}
 for(const p of paths){
  const r=await fetch(base+p)
  if(!r.ok || createHash('sha256').update(Buffer.from(await r.arrayBuffer())).digest('hex')!==p.slice(1,-5)) throw Error(p)
  const edge=r.headers.get('x-edge')
  edges[edge]=(edges[edge]||0)+1
 }
 console.log(edges)
}
