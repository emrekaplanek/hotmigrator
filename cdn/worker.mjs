import fs from 'node:fs'
import {DatabaseSync} from 'node:sqlite'
import {randomUUID} from 'node:crypto'
import {join} from 'node:path'

// A separate SQLite transaction acts as a process lock, released even after a crash.
function acquire(dir,probe=false) {
  fs.mkdirSync(dir,{recursive:true})
  const db=new DatabaseSync(join(dir,'worker.sqlite'),{timeout:0})
  try { db.exec(probe ? 'PRAGMA schema_version' : 'BEGIN EXCLUSIVE') }
  catch(e) {
    db.close()
    if(e.errcode===5) return null
    throw e
  }
  return db
}
function read(dir,name) {
  const file=join(dir,name)
  return fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):{}
}
export function state(dir) {
  const lock=acquire(dir,true)
  try {
    const stats=read(dir,'public/status.json')
    const worker=read(dir,'worker.json')
    let phase=worker.phase || 'idle'
    if(!lock) phase=fs.existsSync(join(dir,'pause-'+worker.id))?'pausing':'running'
    else if(phase==='running') phase='interrupted'
    else if(!worker.id && fs.existsSync(join(dir,'sync.log'))) {
      const match=fs.readFileSync(join(dir,'sync.log'),'utf8').match(/Error: STOP (\d+)/)
      if(match) phase='HTTP '+match[1]
    }
    return {...stats,phase,id:worker.id,active:!lock}
  } finally { lock?.close() }
}
export function pause(dir,id) {
  if(!/^[0-9a-f-]{36}$/.test(id??'')) return
  const s=state(dir)
  if(s.active && s.id===id) fs.writeFileSync(join(dir,'pause-'+id),'')
}
export function worker(dir) {
  const lock=acquire(dir)
  if(!lock) throw Error('İndirme zaten çalışıyor.')
  const id=randomUUID()
  const flag=join(dir,'pause-'+id)
  function publish(phase) {
    fs.writeFileSync(join(dir,'worker.tmp'),JSON.stringify({id,phase}))
    fs.renameSync(join(dir,'worker.tmp'),join(dir,'worker.json'))
  }
  publish('running')
  return {paused:()=>fs.existsSync(flag),finish(phase){
    publish(phase)
    fs.rmSync(flag,{force:true})
    lock.close()
  }}
}
