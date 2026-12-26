// Rasterizes every SVG into the @1x..@4x PNG buckets with resvg (works without a desktop session). With arguments only the icons whose id starts with one of them: node buckets.js Toolbox/ Misc/WT
const fs=require('fs'),path=require('path');const {Resvg}=require('@resvg/resvg-js');const {PNG}=require('pngjs');
const svgRoot=path.join(__dirname,'..','..','..','Svg'),pngRoot=path.join(__dirname,'..','..','..','Png');
function walk(d){return fs.readdirSync(d,{withFileTypes:true}).flatMap(e=>e.isDirectory()?walk(path.join(d,e.name)):e.name.endsWith('.svg')?[path.join(d,e.name)]:[]);}
// A line of one pixel is drawn as a hairline by resvg, which blurs it, so every bitmap is drawn larger and averaged.
const oversampling=8;
const only=process.argv.slice(2);
let n=0;
for(const f of walk(svgRoot)){const rel=path.relative(svgRoot,f).replace(/\.svg$/,'.png');if(only.length&&!only.some(o=>rel.split(path.sep).join('/').startsWith(o)))continue;const svg=fs.readFileSync(f,'utf8');
 for(const s of [1,2,3,4]){const size=16*s;
  // fit into the square canvas: choose the limiting dimension
  const vb=svg.match(/viewBox="0 0 ([\d.]+) ([\d.]+)"/);const w=+vb[1],h=+vb[2];const scale=Math.min(size/w,size/h);
  const major=Math.round(Math.max(w,h)*scale);const large=new Resvg(svg,{fitTo:{mode:w>=h?'width':'height',value:major*oversampling}}).render();
  const width=Math.ceil(large.width/oversampling),height=Math.ceil(large.height/oversampling),pixels=large.pixels;
  const out=new PNG({width:size,height:size});out.data.fill(0);const ox=Math.floor((size-width)/2),oy=Math.floor((size-height)/2);
  // resvg pixels are premultiplied: average them and un-premultiply into the PNG
  for(let y=0;y<height;y++)for(let x=0;x<width;x++){const sum=[0,0,0,0];
   for(let v=y*oversampling;v<Math.min(large.height,(y+1)*oversampling);v++)for(let u=x*oversampling;u<Math.min(large.width,(x+1)*oversampling);u++)for(let c=0;c<4;c++)sum[c]+=pixels[(v*large.width+u)*4+c];
   const o=((y+oy)*size+x+ox)*4,alpha=Math.round(sum[3]/(oversampling*oversampling));if(alpha===0)continue;for(let c=0;c<3;c++)out.data[o+c]=Math.min(255,Math.round(sum[c]*255/sum[3]));out.data[o+3]=alpha;}
  const dest=path.join(pngRoot,'@'+s+'x',rel);fs.mkdirSync(path.dirname(dest),{recursive:true});const data=PNG.sync.write(out);for(let attempt=0;;attempt++){try{fs.writeFileSync(dest,data);break;}catch(e){if(attempt>20)throw e;Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0,250);}}}
 n++;}
console.log('rasterized',n);
