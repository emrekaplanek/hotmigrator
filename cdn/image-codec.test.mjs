import test from 'node:test'
import assert from 'node:assert/strict'
import sharp from 'sharp'
import {allowedImageUrl,normalizeImage} from './image-codec.mjs'

test('only the two catalog image providers are allowed',()=>{
 assert(allowedImageUrl('https://static.wikia.nocookie.net/hotwheels/images/a/ab/Car.jpg/revision/latest'))
 assert(allowedImageUrl('https://findmyhw.com/media/images/A_1/A_1_1.webp'))
 for(const url of ['http://static.wikia.nocookie.net/hotwheels/images/a/ab/Car.jpg','https://localhost/car.jpg','https://static.wikia.nocookie.net.evil.test/hotwheels/images/a/ab/Car.jpg','https://static.wikia.nocookie.net/hotwheels/images/a/ab/Car.svg','https://user:pass@static.wikia.nocookie.net/hotwheels/images/a/ab/Car.jpg'])assert(!allowedImageUrl(url))
})

test('Fandom JPEG/PNG become valid WebP and existing WebP bytes remain unchanged',async()=>{
 const image=sharp({create:{width:4,height:3,channels:3,background:'red'}})
 for(const format of ['jpeg','png','webp']){
  const source=await image.clone().toFormat(format).toBuffer()
  const output=await normalizeImage(source,'image/'+format)
  const metadata=await sharp(output).metadata()
  assert.equal(metadata.format,'webp');assert.equal(metadata.width,4);assert.equal(metadata.height,3)
  if(format==='webp')assert.deepEqual(output,source)
 }
 await assert.rejects(()=>normalizeImage(Buffer.from('<html>blocked</html>'),'text/html'))
 await assert.rejects(()=>normalizeImage(Buffer.from('invalid'),'image/jpeg'))
})
