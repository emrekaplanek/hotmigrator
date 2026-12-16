import {root} from './storage.mjs'
import {state,pause} from './worker.mjs'
import {join} from 'node:path'
if(process.argv[2]==='pause') pause(root,process.argv[3])
console.log(JSON.stringify({...state(root),folder:join(root,'public')}))
