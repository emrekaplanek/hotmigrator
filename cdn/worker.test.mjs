import test from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {spawnSync} from 'node:child_process'
import {worker,state,pause} from './worker.mjs'

function temp(t) {
  const dir=fs.mkdtempSync(join(tmpdir(),'hotmigrator-test-'))
  t.after(()=>fs.rmSync(dir,{recursive:true,force:true}))
  return dir
}

test('only one worker, pause targets one run, resume is manual',t=>{
  const dir=temp(t)
  const job=worker(dir)
  const active=state(dir)
  assert.equal(active.active,true)
  assert.throws(()=>worker(dir),/zaten/)
  pause(dir,active.id)
  assert.equal(job.paused(),true)
  assert.equal(state(dir).phase,'pausing')
  job.finish('paused')
  assert.equal(state(dir).phase,'paused')
  const next=worker(dir)
  pause(dir,active.id)
  assert.equal(next.paused(),false)
  next.finish('finished')
  assert.equal(state(dir).active,false)
})

test('a crashed worker releases its lock',t=>{
  const dir=temp(t)
  const child=spawnSync(process.execPath,['--input-type=module','-e',
    "import {worker} from '"+new URL('./worker.mjs',import.meta.url).href+"';worker(process.env.TEST_DIR);process.exit(0)"],
    {env:{...process.env,TEST_DIR:dir}})
  assert.equal(child.status,0)
  assert.equal(state(dir).phase,'interrupted')
  worker(dir).finish('paused')
})

test('legacy status and HTTP refusal are visible without a download',t=>{
  const dir=temp(t)
  fs.mkdirSync(join(dir,'public'))
  fs.writeFileSync(join(dir,'public/status.json'),JSON.stringify({ready:7,files:6,failed:1,total:10}))
  fs.writeFileSync(join(dir,'sync.log'),'Error: STOP 403 null')
  const s=state(dir)
  assert.equal(s.phase,'HTTP 403')
  assert.equal(s.total-s.ready-s.failed,2)
  assert.equal(s.files,6)
  assert.equal(s.active,false)
})

test('retry only revisits failed URLs, then resume skips verified content',t=>{
  const dir=temp(t)
  const code = `
    import cp from 'node:child_process'
    import {syncBuiltinESMExports} from 'node:module'
    import {createRequire} from 'node:module'
    const sharp=createRequire(process.env.SCRIPT)('sharp')
    const image=await sharp({create:{width:2,height:2,channels:3,background:'red'}}).webp().toBuffer()
    cp.execFileSync=()=>Array.from({length:25},(_,i)=>'abc|'+(i+1)+'|https://findmyhw.com/media/images/demo/'+(i+1)+'.webp').join('\\n')
    syncBuiltinESMExports()
    globalThis.fetch=async url=>{
      console.log('request',url.slice(-6))
      if(process.env.FAIL) return new Response('',{status:403})
      return new Response(image,{headers:{'content-type':'image/webp'}})
    }
    await import(process.env.SCRIPT)
  `
  const run=(fail,retry)=>spawnSync(process.execPath,['--input-type=module','-e',code,'test',...(retry?['--retry']:[])],
    {encoding:'utf8',env:{...process.env,IMAGE_ROOT:dir,FAIL:fail,SCRIPT:new URL('./sync.mjs',import.meta.url).href}})
  const first=run('yes',false)
  assert.notEqual(first.status,0)
  assert.equal(state(dir).phase,'HTTP 403')
  const second=run('',true)
  assert.equal(second.status,0,second.stderr)
  assert.equal(state(dir).ready,20)
  assert.equal(state(dir).failed,0)
  const last=run('',false)
  assert.equal(last.status,0,last.stderr)
  assert.equal(last.stdout.trim().split('\n').length,5)
  assert.equal(state(dir).ready,25)
  assert.equal(state(dir).files,1)
})

for (const mode of ['complete','pause','403']) {
 test('20 parallel downloads drain safely: '+mode,t=>{
  const dir=temp(t)
  const code=`
    import cp from 'node:child_process'
    import fs from 'node:fs'
    import {syncBuiltinESMExports,createRequire} from 'node:module'
    import {setTimeout as wait} from 'node:timers/promises'
    const sharp=createRequire(process.env.SCRIPT)('sharp')
    const image=await sharp({create:{width:2,height:2,channels:3,background:'blue'}}).webp().toBuffer()
    cp.execFileSync=()=>Array.from({length:45},(_,i)=>'abc|'+(i+1)+'|https://findmyhw.com/media/images/demo/'+(i+1)+'.webp').join('\\n')
    syncBuiltinESMExports()
    let active=0,peak=0,calls=0
    globalThis.fetch=async()=>{
      const index=++calls
      peak=Math.max(peak,++active)
      if(process.env.MODE==='pause' && index===20){
        const {id}=JSON.parse(fs.readFileSync(process.env.IMAGE_ROOT+'/worker.json'))
        fs.writeFileSync(process.env.IMAGE_ROOT+'/pause-'+id,'')
      }
      await wait(index===1 ? 10 : 30)
      active--
      if(process.env.MODE==='403' && index===1) return new Response('',{status:403})
      return new Response(image,{headers:{'content-type':'image/webp'}})
    }
    try { await import(process.env.SCRIPT) } catch(e) {
      if(process.env.MODE!=='403' || !e.message.startsWith('STOP 403')) throw e
    }
    console.log(JSON.stringify({peak,active,calls}))
  `
  const result=spawnSync(process.execPath,['--input-type=module','-e',code],{
    encoding:'utf8',timeout:15000,
    env:{...process.env,IMAGE_ROOT:dir,MODE:mode,SCRIPT:new URL('./sync.mjs',import.meta.url).href}
  })
  assert.equal(result.status,0,result.stderr)
  const metrics=JSON.parse(result.stdout.trim())
  assert.equal(metrics.peak,20)
  assert.equal(metrics.active,0)
  assert.equal(metrics.calls,mode==='complete'?45:20)
  const s=state(dir)
  assert.equal(s.active,false)
  assert.equal(s.phase,mode==='complete'?'finished':mode==='pause'?'paused':'HTTP 403')
  assert.equal(s.ready,mode==='complete'?45:mode==='pause'?20:19)
  assert.equal(s.failed,mode==='403'?1:0)
  assert.equal(s.files,1)
 })
}
