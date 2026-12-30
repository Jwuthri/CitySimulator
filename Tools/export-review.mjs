// Export only the static gallery and the exact captures referenced by it.
// Run on the Mac that has produced the review shots. No git or network operations.
import {readFile, writeFile, mkdir, lstat, readdir, unlink} from 'node:fs/promises'
import {fileURLToPath} from 'node:url'
import {join} from 'node:path'
import {execFile} from 'node:child_process'
import {promisify} from 'node:util'
import {Script} from 'node:vm'

const run=promisify(execFile)
const tools=fileURLToPath(new URL('.',import.meta.url))
const root=join(tools,'.pages-preview')
const media=join(root,'captures')
const source=join(tools,'..','Build','Fusion-Master')
const html=await readFile(join(tools,'street-review.html'),'utf8')
const sections=JSON.parse(html.split('const sections=')[1].split('let group,')[0])
const files=new Set(['ReferenceStreet','CurveSale'])
for(const rows of Object.values(sections)){
  for(const [key,,,,before] of rows){
    files.add(key)
    if(before) files.add(before)
  }
}
const index=html.replace('"../Build/Fusion-Master/"+key+".png"','"./captures/"+key+".jpg"')
if(index.includes('../Build/')||/file:|\/Users\//.test(index))throw Error('Unexpected local path in the exported page')
new Script(index.split('<script>')[1].split('</script>')[0])
const missing=[]
for(const key of files){
  if(!/^[a-zA-Z0-9_-]+$/.test(key))throw Error('Invalid capture name')
  const stat=await lstat(join(source,key+'.png')).catch(()=>null)
  if(!stat?.isFile()||stat.size===0)missing.push(key)
}
if(missing.length)throw Error('Generate the missing game captures first: '+missing.join(', '))

async function prepare(folder,allowed){
  await mkdir(folder,{recursive:true})
  if(!(await lstat(folder)).isDirectory())throw Error('Invalid export folder')
  for(const f of await readdir(folder,{withFileTypes:true})){
    if(!allowed(f))throw Error('Unexpected file in export folder: '+f.name)
  }
}
await prepare(root,f=>f.name==='captures'?f.isDirectory():f.isFile()&&['index.html','.nojekyll'].includes(f.name))
await prepare(media,f=>f.isFile()&&/^[a-zA-Z0-9_-]+\.jpg$/.test(f.name))
for(const name of await readdir(media))if(!files.has(name.slice(0,-4)))await unlink(join(media,name))
const todo=Array.from(files)
async function convert(){
  while(todo.length){
    const key=todo.pop()
    const src=join(source,key+'.png'),dest=join(media,key+'.jpg')
    const prior=await lstat(dest).catch(()=>null)
    if(!prior?.size||prior.mtimeMs<(await lstat(src)).mtimeMs){
      await run('/usr/bin/sips',['-s','format','jpeg','-s','formatOptions','88',src,'--out',dest])
    }
    if(!(await lstat(dest)).size)throw Error('Empty image for '+key)
  }
}
await Promise.all(Array.from({length:4},convert))
await writeFile(join(root,'.nojekyll'),'')
await writeFile(join(root,'index.html'),index)
console.log('Prepared '+Object.keys(sections).length+' groups and '+files.size+' captures in '+root)
