// Reconstruct ink lines from the current sprite. The model changes luminance only;
// coverage comes from the original sprite, including transparent hair and effects.
function createLineUpscaler(width, height) {
  const output = document.createElement('canvas')
  output.width = width * 2; output.height = height * 2
  const gl = output.getContext('webgl2', { alpha: true, antialias: false, depth: false, stencil: false })
  if (!gl || !gl.getExtension('EXT_color_buffer_float')) return null
  function shader(type, source) {
    const obj = gl.createShader(type)
    gl.shaderSource(obj, source); gl.compileShader(obj)
    if (!gl.getShaderParameter(obj, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(obj))
    return obj
  }
  const vertex = shader(gl.VERTEX_SHADER, `#version 300 es
    void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}`)
  const header = `#version 300 es
    precision highp float;
    uniform sampler2D inputTex, colorTex;
    out vec4 pixel;
    const vec2 size=vec2(${width}.,${height}.);
    vec4 sampleOffset(vec2 offset){return texture(inputTex,(gl_FragCoord.xy+offset)/size);}
  `
  const sources = petUpscalePasses.map(pass => header + pass + '\nvoid main(){pixel=hook();}')
  sources.push(header + `void main(){
    vec2 p=vec2(gl_FragCoord.x,2.*size.y-gl_FragCoord.y)/2.;
    vec4 base=texture(colorTex,p/size);
    ivec2 sub=ivec2(fract(p)*2.);
    float delta=texelFetch(inputTex,ivec2(p),0)[2*sub.y+sub.x];
    vec4 near=(texture(colorTex,(p+vec2(1.,0.))/size)+texture(colorTex,(p-vec2(1.,0.))/size)
              +texture(colorTex,(p+vec2(0.,1.))/size)+texture(colorTex,(p-vec2(0.,1.))/size))*.25;
    float ink=clamp(dot(base.rgb-near.rgb,vec3(.2126,.7152,.0722))*.45,-.045,.045);
    ink*=smoothstep(.94,1.,min(base.a,near.a));
    pixel=vec4(clamp(base.rgb+(clamp(delta,-.18,.18)+ink)*base.a,0.,base.a),base.a);
  }`)
  const programs = sources.map(source => {
    const program=gl.createProgram(), fragment=shader(gl.FRAGMENT_SHADER, source)
    gl.attachShader(program,vertex); gl.attachShader(program,fragment); gl.linkProgram(program)
    if (!gl.getProgramParameter(program,gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program))
    gl.deleteShader(fragment); gl.useProgram(program)
    gl.uniform1i(gl.getUniformLocation(program,'inputTex'),0)
    gl.uniform1i(gl.getUniformLocation(program,'colorTex'),1)
    return program
  })
  function texture(format, filter) {
    const tex=gl.createTexture()
    gl.bindTexture(gl.TEXTURE_2D,tex); gl.texStorage2D(gl.TEXTURE_2D,1,format,width,height)
    for (const axis of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D,axis,gl.CLAMP_TO_EDGE)
    for (const param of [gl.TEXTURE_MIN_FILTER,gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D,param,filter)
    return tex
  }
  const color=texture(gl.RGBA8,gl.LINEAR)
  const buffers=[0,1].map(() => {
    const tex=texture(gl.RGBA16F,gl.NEAREST), fb=gl.createFramebuffer()
    gl.bindFramebuffer(gl.FRAMEBUFFER,fb)
    gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,tex,0)
    if (gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE) throw new Error('Upscale framebuffer unavailable')
    return {tex,fb}
  })
  gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true)
  return source => {
    if (gl.isContextLost()) return source
    gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D,color)
    gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,gl.RGBA,gl.UNSIGNED_BYTE,source)
    gl.activeTexture(gl.TEXTURE0)
    let input=color
    for (let i=0;i<programs.length;i++) {
      const last=i===programs.length-1, dst=buffers[i%2]
      gl.viewport(0,0,last?output.width:width,last?output.height:height)
      gl.bindFramebuffer(gl.FRAMEBUFFER,last?null:dst.fb)
      gl.useProgram(programs[i]); gl.bindTexture(gl.TEXTURE_2D,input)
      gl.drawArrays(gl.TRIANGLES,0,3); input=dst.tex
    }
    return output
  }
}
