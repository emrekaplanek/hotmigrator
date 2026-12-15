import {existsSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
import {resolve} from 'node:path'

const directory = fileURLToPath(new URL('.', import.meta.url))
const env = resolve(directory, '.env')
if (existsSync(env)) process.loadEnvFile(env)
export const root = resolve(directory, process.env.IMAGE_ROOT || 'data')
