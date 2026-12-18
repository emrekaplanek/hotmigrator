import sharp from 'sharp'

export function allowedImageUrl(value) {
 let u
 try {u=new URL(value)}catch{return false}
 if(u.protocol!=='https:'||u.username||u.password||u.port)return false
 if(u.hostname==='findmyhw.com')return /^\/media\/images\/[\w-]+\/[\w-]+\.webp$/.test(u.pathname)&&!u.search
 return u.hostname==='static.wikia.nocookie.net'&&/^\/hotwheels\/images\/[a-f0-9]\/[a-f0-9]{2}\/.+\.(jpg|jpeg|png|webp)(\/revision\/latest)?$/i.test(u.pathname)&&!u.search
}

export async function normalizeImage(bytes,contentType) {
 if(!['image/webp','image/jpeg','image/png'].includes(contentType?.split(';')[0].trim()))throw Error('unsupported image content type')
 const image=sharp(bytes,{limitInputPixels:24000000,failOn:'warning',animated:false})
 const metadata=await image.metadata()
 if(!['webp','jpeg','png'].includes(metadata.format)||metadata.pages>1)throw Error('unsupported image format')
 await image.stats()
 if(metadata.format==='webp') {
  if(bytes.toString('ascii',8,12)!=='WEBP'||bytes.readUInt32LE(4)+8!==bytes.length)throw Error('invalid WebP')
  return bytes
 }
 // Preserve existing WebP hashes; normalize new JPEG/PNG photos for the same CDN contract.
 return image.rotate().webp({quality:90}).toBuffer()
}
