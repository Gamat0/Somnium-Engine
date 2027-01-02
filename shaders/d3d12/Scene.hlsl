// SPDX-License-Identifier: MIT
// Contrato de native/d3d12/Renderer.h. Saída linear, RTV e texturas sRGB.
struct Light {
    float4 positionRange;
    float4 colorPower;
};
cbuffer Scene : register(b0) {
    row_major float4x4 viewProjection;
    float4 eyeTime;
    float4 backgroundFog;
    float4 skyPower;
    float4 ground;
    float4 sunDirection;
    float4 sunPower;
    Light lights[4];
    float4 shadow;
    float4 lightDirections[4];
    float4 grade, lens, film, glare, edgeColor, balance;
    float4 mixRed, mixGreen, mixBlue, splitShadows, splitHighlights;
    float4 radial, bloomTint, grainSettings;
    float4 liftGrade, gammaGrade, gainGrade;
    float4 screenTexel;
    uint4 lightGrid; // colunas, linhas, palavras da máscara, tamanho de bloco
    uint4 editorOptions; // seleção, início 2D, faces locais, lado da face em texels
    float4 screenStrength;
};
cbuffer Object : register(b1) {
    uint mesh, textureId, flags, programId;
    row_major float4x4 world;
    float4 color;
    float4 emissionMetal;
    float4 uvTransform;
    float4 surface;
    float4 velocityGravity;
    float4 endColor;
};
static const uint Unlit = 1, Alpha = 2, Additive = 4, Overlay = 8, PointFilter = 16, Particles = 32, Wrap = 64;
static const uint Backdrop = 512, Grid = 1024, Lagoon = 2048, NoReceive = 4096;
static const uint DetailMaps = 1048576, Skybox = 134217728;
static const uint SpriteLit = 268435456;
static const uint IgnoreAlpha = 4194304, NormalYUp = 8388608, UnlitEmission = 16777216;
static const float Pi = 3.14159265359;
Texture2D baseMap : register(t0);
Texture2D<float> sunDepth : register(t1);
Texture2D glowMap : register(t2);
Texture2D normalMap : register(t3);
Texture2D metalRoughMap : register(t4);
Texture2D occlusionMap : register(t5);
Texture2D emissionMap : register(t6);
struct LocalLight {
    float4 positionRange, colorPower, directionCutoff, cone;
};
StructuredBuffer<LocalLight> localSources : register(t7);
ByteAddressBuffer lightMasks : register(t8);
Texture2D<float> localDepth : register(t9);
struct LocalFace {
    float4 originFar, rightScale, upA, forwardB;
};
cbuffer Projectors : register(b2) { LocalFace projectors[8]; };
cbuffer ShadowPass : register(b3) { uint shadowFace; };
SamplerState linearClamp : register(s0);
SamplerState linearWrap : register(s1);
SamplerState nearest : register(s2);
SamplerComparisonState shadowPCF : register(s3);

struct Vertex {
    float3 position : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    float4 tint : COLOR0;
    float4 row0 : INSTANCE0;
    float4 row1 : INSTANCE1;
    float4 row2 : INSTANCE2;
    float4 row3 : INSTANCE3;
    float4 instanceColor : INSTANCE4;
    float4 instanceUV : INSTANCE5;
};
struct Varying {
    float4 position : SV_Position;
    float3 worldPosition : TEXCOORD0;
    float3 normal : TEXCOORD1;
    float2 uv : TEXCOORD2;
    float4 tint : COLOR0;
};
float3 unit(float3 v) {
    return v * rsqrt(max(dot(v, v), 1e-16));
}
float3 transformNormal(Vertex input) {
    // Cofatores para a inversa transposta com escala não uniforme ou espelhada.
    float3 n = input.normal;
    float3 x = input.row0.xyz, y = input.row1.xyz, z = input.row2.xyz;
    float3 c = cross(y, z);
    float3 result = c * n.x + cross(z, x) * n.y + cross(x, y) * n.z;
    return unit(dot(x, c) < 0 ? -result : result);
}
Varying VSMain(Vertex v) {
    Varying o;
    o.uv = v.uv * v.instanceUV.xy + v.instanceUV.zw;
    o.tint = v.tint * v.instanceColor;
    o.normal = transformNormal(v);
    float3 origin = v.position;
    if (flags & Particles) {
        float f = frac(eyeTime.w / max(0.0001, surface.w) + v.normal.x);
        float t = f * surface.w;
        origin += velocityGravity.xyz * t;
        origin.y += 0.5 * velocityGravity.w * t * t;
        o.tint.rgb = v.tint.rgb * lerp(v.instanceColor.rgb, endColor.rgb, f) * sin(f * Pi);
    }
    o.worldPosition = mul(float4(origin, 1), float4x4(v.row0,v.row1,v.row2,v.row3)).xyz;
    if (flags & Particles) {
        float3 right = unit(float3(viewProjection[0].x, viewProjection[1].x, viewProjection[2].x));
        float3 up = unit(float3(viewProjection[0].y, viewProjection[1].y, viewProjection[2].y));
        o.worldPosition += (right * (v.uv.x - 0.5) + up * (0.5 - v.uv.y)) * surface.z;
    }
    o.position = (flags & Overlay) ? float4(v.position, 1) : mul(float4(o.worldPosition, 1), viewProjection);
    return o;
}

// Projeção ortográfica no espaço da luz. A profundidade cresce na direção oposta ao sol.
float3 shadowSpace(float3 p) {
    float3 l = unit(sunDirection.xyz);
    float3 x = unit(cross(abs(l.y) > 0.99 ? float3(1, 0, 0) : float3(0, 1, 0), l));
    float3 y = cross(l, x);
    float3 d = (p - shadow.xyz) / max(shadow.w, 0.0001);
    return float3(dot(x, d), dot(y, d), 0.5 - dot(l, d) * 0.125);
}
struct ShadowVertex {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float alpha : COLOR0;
};
float4 localClip(float3 delta, LocalFace face) {
    float z=dot(delta,face.forwardB.xyz);
    float2 xy=float2(dot(delta,face.rightScale.xyz),dot(delta,face.upA.xyz));
    return float4(xy*face.rightScale.w,face.forwardB.w-z*face.upA.w,z);
}
ShadowVertex VSShadow(Vertex v) {
    ShadowVertex o;
    float3 p = mul(float4(v.position, 1), float4x4(v.row0,v.row1,v.row2,v.row3)).xyz;
    if (shadowFace == 0) o.position = float4(shadowSpace(p), 1);
    else {
        LocalFace face=projectors[shadowFace-1];
        o.position=localClip(p-face.originFar.xyz,face);
    }
    o.uv = v.uv * v.instanceUV.xy + v.instanceUV.zw;
    o.alpha = v.tint.a * v.instanceColor.a;
    return o;
}
float4 texel(float2 uv) {
    float4 v;
    if (flags & PointFilter) v = baseMap.Sample(nearest, uv);
    else if (flags & Wrap) v = baseMap.Sample(linearWrap, uv);
    else v = baseMap.Sample(linearClamp, uv);
    if (flags & IgnoreAlpha) v.a = 1;
    return v;
}
void PSShadow(ShadowVertex v) {
    // ShadowsOnly e TwoSidedShadow são decididos antes da rasterização.
    // As duas modalidades preservam UV, opacidade e o mesmo limiar de recorte.
    clip(texel(v.uv).a * v.alpha - max(surface.y, 0.02));
}
// Só o canal A do alvo FP16 é gravado nesta etapa. A cobertura de MSAA
// continua disponível após o resolve. O fundo e a cena usam alfa até 1.
float4 PSSelection(Varying i) : SV_Target {
    clip(texel(i.uv).a * i.tint.a - max(surface.y, 0.04));
    return float4(0,0,0,5);
}
float visibility(float3 p, float3 n) {
    bool hard=sunDirection.w>=2;
    float strength=1-saturate(sunDirection.w-(hard ? 2.0 : 0.0));
    if (shadow.w <= 0 || strength <= 0 || (flags & NoReceive)) return 1;
    uint width, height;
    sunDepth.GetDimensions(width,height);
    float2 texelUV = rcp(float2(width,height));
    float3 l = unit(sunDirection.xyz);
    float3 x = unit(cross(abs(l.y) > 0.99 ? float3(1, 0, 0) : float3(0, 1, 0), l));
    float3 y = cross(l,x);
    float2 slope = float2(dot(n,x),-dot(n,y));
    // Uma comparação bilinear alcança até um texel em cada eixo.
    // Projete esse retângulo na normal do receptor. O deslocamento
    // desaparece de frente, preservando a sombra de objetos próximos.
    float normalBias = hard ? 0.0 : 2.0 * shadow.w * dot(abs(slope),texelUV);
    float3 proj = shadowSpace(p + n * normalBias);
    if (any(abs(proj.xy) > 1) || proj.z <= 0 || proj.z >= 1) return 1;
    float2 uv = proj.xy * float2(0.5, -0.5) + 0.5;
    // Reduza a oclusão onde acaba a informação do mapa. Use a face
    // mais próxima para não somar duas transições nos cantos.
    float2 margin = min(uv,1.0-uv) / texelUV;
    float depthMargin = min(proj.z,1.0-proj.z) * 4.0 * min(width,height);
    float coverage = smoothstep(0.0,24.0,min(min(margin.x,margin.y),depthMargin));
    // A profundidade cobre 8 raios. Reserve 1/16 de texel para arredondamento.
    float depthBias = max(texelUV.x,texelUV.y) / 64.0;
    // Cada amostra do PCF cai em um ponto diferente do plano receptor.
    // Compense a variação de profundidade para o piso não sombrear a si
    // próprio quando o sol está perto do horizonte.
    float2 gradient = 0.25 * slope / max(0.001,dot(n,l));
    [branch] if (hard) {
        // Uma profundidade bruta. Levar o receptor ao centro desse texel
        // dispensa o deslocamento de normal que cobre a vizinhança bilinear.
        float2 size=float2(width,height);
        float2 cell=min(floor(uv*size),size-1);
        float2 offset=(cell+.5)*texelUV-uv;
        float reference=proj.z+dot(offset,gradient)-depthBias;
        float visible=step(reference,sunDepth.Load(int3(cell,0)));
        return lerp(1.0,visible,coverage*strength);
    }
    float sum = 0;
    [unroll] for (int i = -1; i <= 1; ++i)
        [unroll] for (int j = -1; j <= 1; ++j) {
            float2 offset = float2(i,j) * texelUV;
            sum += sunDepth.SampleCmpLevelZero(shadowPCF, uv + offset, proj.z + dot(offset,gradient) - depthBias);
        }
    return lerp(1.0, sum / 9, coverage*strength);
}

// Modelo de microfacetas GGX para a luz solar e as luzes pontuais.
// SOMNIUM_UNIVERSAL_LOBE_BEGIN
// Ao polir a superfície, a largura mínima do reflexo é 1/128.
float somUniversalLobe(float a2, float nh, float lh) {
    float variance = max(a2, 1.0 / 16384.0);
    float h2 = nh * nh;
    float width = (1.0 - h2) + h2 * variance + 0.00001;
    float view = max(0.1, lh * lh);
    return variance / (view * width * width * (2.0 + 4.0 * sqrt(variance)));
}
// SOMNIUM_UNIVERSAL_LOBE_END

float3 directLight(float3 base, float3 n, float3 v, float3 l, float3 energy, float a2, float metal) {
    float nl = saturate(dot(n, l)), nv = saturate(dot(n, v));
    float3 h = unit(l + v);
    float nh = saturate(dot(n, h)), vh = saturate(dot(v, h));
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), base, metal);
    if (grainSettings.z == 1.0) {
        float specular = somUniversalLobe(a2, nh, saturate(dot(l, h)));
        return energy * nl * (0.96 * base * (1.0 - metal) + f0 * specular);
    }
    // Em incidência normal d = a². Um piso fixo no denominador de D
    // invertia a intensidade do pico de GGX nas menores rugosidades.
    float d = max(a2, (1 - nh * nh) + nh * nh * a2);
    float distribution = a2 / (Pi * d * d);
    float gv = nl * sqrt(nv * nv * (1 - a2) + a2);
    float gl = nv * sqrt(nl * nl * (1 - a2) + a2);
    float geometry = 0.5 / max(gv + gl, 1e-6);
    float f = 1 - vh;
    float3 fresnel = f0 + (1 - f0) * (f*f*f*f*f);
    // Só a fração que atravessa a interface alimenta o lóbulo difuso.
    float3 diffuse = base * (1 - metal) * (1 - fresnel) / Pi;
    return energy * nl * (diffuse + distribution * geometry * fresnel);
}
uint cubeFace(float3 d) {
    float3 a=abs(d);
    if (a.x>=a.y && a.x>=a.z) return d.x>=0 ? 0u : 1u;
    if (a.y>=a.z) return d.y>=0 ? 2u : 3u;
    return d.z>=0 ? 4u : 5u;
}

// Quatro profundidades brutas em ordem de leitura. Corrigir o plano em cada
// texel evita deslocar toda a sombra para cobrir o erro da filtragem bilinear.
float compareLocal(float2 uv, float z, float2 gradient, float2 wx, float2 wy) {
    float4 depths=localDepth.GatherRed(nearest,uv).wzxy;
    float4 plane=z+float4(0,gradient.x,gradient.y,gradient.x+gradient.y);
    return dot(step(depths,max(0.0,plane)),wx.xyxy*wy.xxyy);
}
float localVisibility(float3 delta, float3 receiver, LocalLight source) {
    uint index=(uint)source.cone.z-1u;
    if (source.directionCutoff.w<=0) index+=cubeFace(delta);
    LocalFace face=projectors[index];
    float4 clipPos=localClip(delta,face);
    if (clipPos.z>=clipPos.w || clipPos.w>=face.originFar.w) return 1;
    float2 uv=clipPos.xy/clipPos.w*float2(.5,-.5)+.5;
    float side=(float)editorOptions.w;
    // Com duas bordas de guarda renderizadas, a janela 4x4 cabe até nas
    // costuras. O limite também protege o tile vizinho de arredondamentos.
    float2 center=clamp(uv*side-.5,1.0,side-2.001);
    float2 tile=float2(index%4u,index/4u);
    // Em perspectiva invertida Z/W = B/z - A. No plano do receptor, 1/z varia
    // linearmente em UV. O viés residual cobre precisão D32 e subpixel.
    float planeDistance=dot(receiver,delta);
    float divisor=max(abs(planeDistance),clipPos.w*1e-5);
    float2 projected=float2(dot(receiver,face.rightScale.xyz),-dot(receiver,face.upA.xyz));
    float2 g=projected*(2.0*face.forwardB.w*sign(planeDistance)/(side*face.rightScale.w*divisor));
    float bias=1.2e-6*face.forwardB.w/clipPos.w+(abs(g.x)+abs(g.y))/64.0;
    float visibility;
    [branch] if (source.cone.w>=.5) {
        float2 cell=floor(center+.5);
        float z=clipPos.z/clipPos.w+dot(cell-center,g)+bias;
        // O atlas local tem Z invertido, ao contrário do mapa solar.
        visibility=step(localDepth.Load(int3(tile*side+cell,0)),max(0.0,z));
    } else {
        float2 phase=frac(center);
        float2 texel=1.0/(side*float2(4,2));
        float2 origin=(tile*side+floor(center))*texel;
        float z=clipPos.z/clipPos.w-dot(1+phase,g)+bias;
        // Filtro triangular contínuo com interpolação entre centros adjacentes.
        float4 wx=float4(1-phase.x,2-phase.x,1+phase.x,phase.x);
        float4 wy=float4(1-phase.y,2-phase.y,1+phase.y,phase.y);
        float value=compareLocal(origin,z,g,wx.xy,wy.xy)
            +compareLocal(origin+float2(2*texel.x,0),z+2*g.x,g,wx.zw,wy.xy)
            +compareLocal(origin+float2(0,2*texel.y),z+2*g.y,g,wx.xy,wy.zw)
            +compareLocal(origin+2*texel,z+2*(g.x+g.y),g,wx.zw,wy.zw);
        visibility=saturate(value/16);
    }
    if (source.positionRange.w<=0)
        visibility=lerp(visibility,1.0,smoothstep(.9,1.0,length(delta)/face.originFar.w));
    return lerp(1.0,visibility,saturate(source.cone.y));
}
// SOMNIUM_SPOT_CONE_BEGIN
float somSpotCone(float edge, float signedInner, float angle) {
    float inner = abs(signedInner);
    if (inner <= edge) return step(edge, angle);
    if (signedInner >= 0.0) return smoothstep(edge, max(edge + 1e-7, inner), angle);
    float t = clamp((angle - edge) / (inner - edge), 0.0, 1.0);
    return t * t;
}
// SOMNIUM_SPOT_CONE_END
// SOMNIUM_LOCAL_RANGE_BEGIN
// Distância e raio em metros. O alcance usa a distância geométrica,
// sem o raio da fonte nem o piso numérico do denominador.
float somLocalEnergy(float dist2, float reach, float profile, float power, float sourceCode) {
    if (dist2 <= 0.0) return 0.0;
    // 0 e 1 são os modos de sombra e ±2 é o expoente Web. A partir de 3,
    // a magnitude guarda milímetros fracionários. O sinal pertence ao modo de cada renderizador.
    float radius = abs(sourceCode) >= 3.0 ? (abs(sourceCode) - 3.0) * 0.001 : 0.025;
    float radius2 = profile == 2.0 ? radius * radius : 0.0;
    float floor2 = profile == 1.0 || profile == 2.0 ? 0.0001 : 0.01;
    float energy = power / max(floor2, dist2 + radius2);
    if (reach > 0.0) {
        float q = clamp(dist2 / (reach * reach), 0.0, 1.0);
        float fade = 1.0 - q * q;
        energy *= fade * fade;
    }
    return energy;
}
// SOMNIUM_LOCAL_RANGE_END
float3 localLighting(float3 position, float3 albedo, float3 n, float3 v, float a2, float metal,
                     float3 receiver, LocalLight light, bool projectShadows) {
    float3 delta = light.positionRange.xyz - position;
    float dist2 = dot(delta, delta);
    float falloff = somLocalEnergy(dist2, light.positionRange.w, grainSettings.z, light.colorPower.w, light.cone.w);
    if (falloff <= 0) return 0;
    float3 l = unit(delta);
    if (light.directionCutoff.w > 0) {
        float angle = dot(-l, unit(light.directionCutoff.xyz));
        float edge = light.directionCutoff.w;
        falloff *= somSpotCone(edge, light.cone.x, angle);
    }
    if (projectShadows && (falloff<=0 || dot(n,l)<=0)) return 0;
    [branch] if (projectShadows && light.cone.z>0 && !(flags & NoReceive))
        falloff*=localVisibility(-delta,receiver,light);
    return directLight(albedo, n, v, l, light.colorPower.rgb * falloff, a2, metal);
}
// O céu e a grade usam os mesmos raios da câmera da cena. O fundo é desenhado
// antes da geometria. A grade não é serializada nem aparece durante a partida.
// SOMNIUM_SKY_BEGIN
float hash2(float2 p) {
    float3 q = frac(float3(p.x, p.y, p.x) * float3(0.1031,0.0973,0.1099));
    q += dot(q, q.yzx + 19.19);
    return frac((q.x + q.z) * q.y);
}
float cloudNoise(float2 p) {
    float2 a=floor(p), t=frac(p);
    t = t*t*(3.0-2.0*t);
    return lerp(lerp(hash2(a), hash2(a+float2(1,0)), t.x),
                lerp(hash2(a+float2(0,1)), hash2(a+1.0), t.x),t.y);
}
float3 lagoonColor(float3 ray) {
    float h=ray.y;
    float3 water=lerp(float3(.023,.38,.44), float3(.028,.116,.35),saturate(-h*1.32));
    float3 sky=lerp(float3(.068,.9,.87), float3(.001,.5,.74),saturate(h*2.65));
    sky=lerp(sky,float3(.012,.15,.56),saturate((h-.23)*1.45));
    float2 p = ray.xz/max(.075,h)*1.22 + float2(4.7,17.4);
    float v=cloudNoise(p)*.56 + cloudNoise(p*2.28)*.26 +
            cloudNoise(p*5.3)*.12 + cloudNoise(p*11.6)*.06;
    float haze=smoothstep(.607,.865,v)*smoothstep(.045,.159,h);
    sky=lerp(sky,float3(.83,.98,1),haze*.54);
    return lerp(water,sky,smoothstep(-.053,.041,h));
}
// O panorama é equirretangular. A direção -Z fica no centro com giro zero.
float2 skyCoordinates(float3 ray, float turn) {
    float a=0.0;
    if (abs(ray.x)+abs(ray.z) > 0.00001) {
#ifdef SOMNIUM_WEBGL
        a=atan(ray.x,-ray.z);
#else
        a=atan2(ray.x,-ray.z);
#endif
    }
    return float2(frac(0.5 + a*0.159154943 + turn),acos(clamp(ray.y,-1.0,1.0))*0.318309886);
}

float skyCloudLayer(float3 ray, float cover) {
    if (cover <= 0.0 || ray.y <= 0.0) return 0.0;
    // Projeção em uma camada curva, sem ponto de fuga singular no horizonte.
    float2 p = ray.xz/(ray.y + 0.14)*1.45 + float2(4.7,17.4);
    float2 v = float2(p.x*0.84+p.y*0.54, p.y*0.84-p.x*0.54);
    float n = cloudNoise(p)*0.50 + cloudNoise(v*2.18)*0.26 +
              cloudNoise(p*5.04)*0.14 + cloudNoise(v*10.03)*0.07 + cloudNoise(p*21.43)*0.03;
    float threshold = 0.83 - 0.61*cover;
    return smoothstep(threshold,threshold+0.175,n)*smoothstep(0.0,0.16,ray.y)*smoothstep(0.0,0.13,cover);
}

// Todos os cálculos usam luz linear. O mesmo vetor aponta do mundo para a
// fonte na iluminação das superfícies, na câmera de sombra e no céu.
float3 atmosphere(float3 ray, float3 source, float clouds, float haze) {
    float up = saturate(ray.y);
    float daylight = smoothstep(-0.16,0.22,source.y);
    float twilight = (1.0-smoothstep(0.0,0.32,abs(source.y)))*smoothstep(-0.24,-0.055,source.y);
    float facing = saturate(0.5 + 0.5*dot(source,ray));
    float warmth = twilight * (0.16+0.84*pow(facing,5.0));
    float3 zenith = lerp(float3(0.0012,0.0024,0.010),float3(0.020,0.136,0.43),daylight);
    float3 skyline = lerp(float3(0.013,0.025,0.061),float3(0.66,0.81,0.96),daylight);
    skyline = lerp(skyline,float3(1.22,0.405,0.115),warmth);
    float3 band = lerp(float3(0.006,0.012,0.041),float3(0.155,0.477,0.86),daylight);
    band = lerp(band,float3(0.49,0.21,0.245),warmth*0.70);
    float density = 0.55+1.55*haze;
    float3 colorSky = lerp(zenith,band,exp(-2.9*up/density));
    colorSky = lerp(colorSky,skyline,exp(-10.0*up/density));
    if (daylight < 1.0 && up > 0.0) {
        float2 field = ray.xz*(280.0/(1.0+up));
        float2 cell = floor(field);
        float2 spot = frac(field) - (float2(hash2(cell),hash2(cell+11.3))*0.64+0.18);
        float stars = smoothstep(0.976,1.0,hash2(cell+5.7))*(1.0-smoothstep(0.035,0.19,length(spot)));
        colorSky += float3(0.6,0.78,1.0)*stars*(1.0-daylight)*smoothstep(0.0,0.35,up);
    }
    float mist = skyCloudLayer(ray,clouds);
    float3 cloudBase = lerp(float3(0.012,0.017,0.044),float3(0.56,0.69,0.82),daylight);
    float3 cloudLight = lerp(float3(0.035,0.045,0.085),float3(1.02,1.04,1.05),daylight);
    cloudLight = lerp(cloudLight,float3(1.35,0.65,0.32),twilight*(0.35+0.65*facing));
    float3 cloud = lerp(cloudLight,cloudBase,mist*(0.85-0.5*pow(facing,7.0)));
    colorSky = lerp(colorSky,cloud,0.88*mist);
    float3 groundSky = lerp(float3(0.0015,0.003,0.008),float3(0.104,0.139,0.185),daylight);
    groundSky = lerp(groundSky,skyline,0.84*exp(8.0*min(0.0,ray.y)/density));
    return lerp(groundSky,colorSky,smoothstep(-0.021,0.009,ray.y));
}

float3 skyboxColor(float3 ray, float3 source, float4 power, float4 paramsSky, float3 tint,
                   float3 panorama, bool hasPanorama) {
    bool lit = power.w > 0.0 && dot(power.rgb,power.rgb) > 0.0;
    // Mesmo apagada, a direcional conserva a altura do sol durante a noite.
    float3 axis = dot(source,source) > 0.5 ? source : float3(0.0,1.0,0.0);
    float3 result = hasPanorama ? panorama : atmosphere(ray,axis,paramsSky.z,paramsSky.w);
    float radius = paramsSky.y;
    if (lit && radius > 0.0) {
        // A distância de corda continua precisa até para um disco de poucos pixels.
        float d=length(ray-axis);
        float aa=max(0.00005,0.55*fwidth(d));
        float disc=1.0-smoothstep(radius-aa,radius+aa,d);
        float a=d/radius;
        float glow=0.58/(1.0+0.8*a*a) + (0.045+0.24*paramsSky.w)*exp(-4.8*d);
        float above = hasPanorama ? 1.0 : smoothstep(-0.045,0.012,ray.y)*smoothstep(-0.095,0.01,axis.y);
        float3 warmth=lerp(float3(1.0,0.55,0.24),float3(1.0,0.98,0.95),smoothstep(0.0,0.35,axis.y));
        result += above*warmth*power.rgb*(disc*min(9.0,3.8*power.w)+glow*min(4.0,sqrt(power.w)));
    }
    return result*paramsSky.x*tint;
}
// SOMNIUM_SKY_END
float4 backdrop(float2 uv) {
    float2 coord = (uv*float2(2,-2)+float2(-1,1))*surface.xy;
    float3 off = coord.x*world[0].xyz + coord.y*world[1].xyz;
    float3 direction=unit(off*(1-surface.z) - world[2].xyz);
    float3 base=(flags & Lagoon) ? lagoonColor(direction):color.rgb;
    if (flags & Skybox) {
        // Em ortográfica, o céu usa uma janela angular fixa de 60°, independente do zoom.
        float3 ray = surface.z > 0.5 ? unit(off*(0.577350269/surface.y)-world[2].xyz) : direction;
        float3 panorama = float3(0.0,0.0,0.0);
        if (textureId != 0) {
            float2 skyUV=skyCoordinates(ray,velocityGravity.y);
            uint w,h;
            baseMap.GetDimensions(w,h);
            skyUV.y=clamp(skyUV.y,0.5/h,1.0-0.5/h);
            panorama=baseMap.SampleLevel(linearWrap,skyUV,0.0).rgb;
        }
        base=skyboxColor(ray,sunDirection.xyz,sunPower,endColor,emissionMetal.rgb,panorama,textureId != 0);
    }
    if (flags & Grid) {
        float3 origin=eyeTime.xyz+off*surface.z;
        float component=surface.w ? direction.z:direction.y;
        float d=-(surface.w ? origin.z:origin.y) / (abs(component)<.00001 ? .00001:component);
        float3 hit=origin+d*direction;
        float2 cell=(surface.w ? hit.xy:hit.xz)/velocityGravity.x;
        float2 pixel=max(fwidth(cell), .00001);
        float2 delta=abs(frac(cell+.5)-.5)/pixel;
        float2 axis=abs(cell)/pixel;
        float2 coverage=(1-smoothstep(.05,1.05,delta))*(1-smoothstep(.1,.6,pixel));
        float amount=d>0 ? 1-smoothstep(8,62,d/velocityGravity.x):0;
        float3 ink=lerp(float3(.38,.4,.43),float3(.08,.2,.51),1-smoothstep(.5,1.25,axis.x));
        ink=lerp(ink,float3(.51,.095,.07),1-smoothstep(.5,1.25,axis.y));
        base=lerp(base,ink,amount*.18*max(coverage.x,coverage.y));
    }
    return float4(base,1);
}
// O compilador de materiais gera apenas operações de cor, sem acesso a arquivos ou recursos externos.
float3 surfaceColor(float3 albedo, float2 uv, float3 normal, float3 position, float time) {
    /*SOMNIUM_SURFACE*/
    return albedo;
}
float3 mapSample(Texture2D source, float2 uv) {
    if (flags & Wrap) return source.Sample(linearWrap, uv).rgb;
    return source.Sample(linearClamp, uv).rgb;
}
float3 surfaceView(float3 p) {
    float3 toEye = eyeTime.xyz - p;
    // Em ortográfica W é constante. Raios paralelos evitam que o reflexo
    // deslize sobre a malha quando a câmera se desloca lateralmente.
    float3 wAxis = float3(viewProjection[0].w,viewProjection[1].w,viewProjection[2].w);
    if (any(wAxis != 0)) return unit(toEye);
    float3 depthAxis = float3(viewProjection[0].z,viewProjection[1].z,viewProjection[2].z);
    return unit(dot(depthAxis,toEye) < 0 ? -depthAxis : depthAxis);
}
// Constrói a base tangente com as derivadas das UVs. O sinal do determinante
// conserva a orientação de ilhas espelhadas. UVs degeneradas usam a normal da malha.
float3 normalFromUV(float3 n, float3 p, float2 uv, float3 value, float strength, out float variance) {
    variance = 0;
    float3 dx = ddx(p), dy = ddy(p);
    float2 du = ddx(uv), dv = ddy(uv);
    float det = du.x*dv.y - dv.x*du.y;
    float3 t = (dx*dv.y - dy*du.y)*sign(det);
    float3 b = (dy*du.x - dx*dv.x)*sign(det);
    t -= n*dot(n,t);
    if (abs(det)<1e-14 || dot(t,t)<1e-18 || dot(b,b)<1e-18 || strength==0) return n;
    t = unit(t);
    b = cross(n,t) * sign(dot(cross(n,t),b));
    float3 q=value*2-1;
    // Os mips lineares guardam E[N]. Para normais unitárias a variância
    // total é 1-|E[N]|². Divida entre dois eixos e desconte o erro RGB8.
    variance = 0.5 * max(0.0, 1.0-dot(q,q)-0.014) * strength * strength;
    if (flags & NormalYUp) q.y = -q.y;
    float3 mapped = strength*(t*q.x+b*q.y)+n*q.z;
    return dot(mapped,mapped)>1e-10 ? unit(mapped) : n;
}
// SGSpriteLight ocupa os mesmos quatro vetores de LocalLight. As luzes 2D
// vêm depois das 3D no SRV e nunca entram nas máscaras de blocos da cena.
float3 spriteLighting(float2 position) {
    uint first = editorOptions.y + (uint)surface.z;
    float3 total = localSources[first].cone.rgb;
    [loop] for (uint k=0; k<(uint)surface.w; ++k) {
        LocalLight source = localSources[first+k];
        float2 delta = position - source.positionRange.xy;
        float distance2 = dot(delta,delta);
        float inner = source.positionRange.z, outer = source.positionRange.w;
        if (distance2 >= outer*outer) continue;
        float weight = 1.0;
        if (distance2 > inner*inner) {
            float t = saturate((outer - sqrt(distance2)) / (outer - inner));
            weight = pow(t,source.colorPower.w);
        }
        float4 cone = source.directionCutoff;
        if (cone.w < Pi && distance2 > 0.0) {
            float angle = atan2(abs(cone.x*delta.y - cone.y*delta.x),dot(cone.xy,delta));
            if (angle > cone.w) continue;
            if (angle > cone.z) weight *= saturate((cone.w-angle)/(cone.w-cone.z));
        }
        total += weight * source.colorPower.rgb;
    }
    return total;
}
float4 shadePixel(Varying i, bool projectShadows) {
    if (flags & Backdrop) return backdrop(i.uv);
    float4 diffuse = texel(i.uv) * i.tint;
    clip(diffuse.a - surface.y);
    if (flags & Overlay) return diffuse;
    // No passe opaco o recorte é binário. O alfa decide a cobertura antes
    // de escrever. Mistura e partículas precisam do valor fracionário.
    if (surface.y > 0 && !(flags & (Alpha | Additive | Particles))) diffuse.a = 1.0;
    if (flags & 8192) return float4(0.018,0.062,0.095,1);
    if (flags & 32768) return float4(frac(i.uv),.05,1);
    if (flags & 65536) return float4((1-exp(-distance(eyeTime.xyz,i.worldPosition)*.048)).xxx,1);
    float rough = surface.x, metal = emissionMetal.w, ao = 1-surface.w;
    float3 emission = emissionMetal.rgb;
    float3 shadingNormal=unit(i.normal);
    float normalVariance=0;
    if (flags & DetailMaps) {
        if (velocityGravity.x > 0)
            shadingNormal=normalFromUV(shadingNormal, i.worldPosition, i.uv, mapSample(normalMap,i.uv),endColor.x,normalVariance);
        if (velocityGravity.y > 0) {
            float3 mr=mapSample(metalRoughMap,i.uv);
            rough *= mr.g;
            metal *= mr.b;
        }
        if (velocityGravity.z > 0) ao *= lerp(1,mapSample(occlusionMap,i.uv).r,saturate(endColor.y));
        if (velocityGravity.w > 0) emission *= mapSample(emissionMap,i.uv);
    }
    if (flags & 16384) return float4(shadingNormal*.5+.5,1);
    if (flags & 262144) return float4(rough.xxx,1);
    if (flags & 524288) return float4(metal.xxx,1);
    if (flags & SpriteLit) diffuse.rgb *= spriteLighting(i.worldPosition.xy);
    diffuse.rgb = surfaceColor(diffuse.rgb, i.uv, unit(i.normal), i.worldPosition, eyeTime.w);
    if (flags & 131072) return diffuse;
    float3 result = diffuse.rgb;
    if (flags & UnlitEmission) result += emission;
    if (!(flags & (Unlit | Particles))) {
        // Uma largura GGX por pixel, compartilhada por todas as fontes.
        float r = clamp(rough,0.045,1.0);
        float a2 = min(1.0,r*r*r*r + normalVariance);
        metal = saturate(metal);
        float3 albedo = saturate(diffuse.rgb);
        float3 n = shadingNormal;
        float3 v = surfaceView(i.worldPosition);
        if (dot(n, v) < 0) n = -n;
        if (surface.z > 0) {
            // Relevo da luminância, sem exigir tangentes no modelo de origem.
            float3 dx=ddx(i.worldPosition), dy=ddy(i.worldPosition);
            float3 r1=cross(dy,n), r2=cross(n,dx);
            float det=dot(dx,r1);
            float value=dot(diffuse.rgb,float3(.2126,.7152,.0722));
            float3 grad=(ddx(value)*r1 + ddy(value)*r2) * sign(det) / max(abs(det),1e-8);
            n=unit(n-surface.z*.013*grad);
        }
        float3 sky = lerp(ground.rgb, skyPower.rgb, 0.5 + 0.5 * n.y);
        result = emission + sky * skyPower.w * diffuse.rgb * (1 - metal) * ao / Pi;
        float3 receiver=0;
        if (sunPower.w>0 || (projectShadows && editorOptions.z!=0))
            receiver=unit(cross(ddx(i.worldPosition),ddy(i.worldPosition)));
        if (sunPower.w > 0) {
            if (dot(receiver,sunDirection.xyz)<0) receiver=-receiver;
            result += directLight(albedo, n, v, unit(sunDirection.xyz),
                                  sunPower.rgb * sunPower.w * visibility(i.worldPosition, receiver), a2, metal);
        }
        if (lightGrid.z != 0) {
            uint2 tile = min(uint2(i.position.xy) / max(lightGrid.w,1u),lightGrid.xy-1u);
            uint offset = (tile.x+tile.y*lightGrid.x)*lightGrid.z;
            [loop] for (uint word=0;word<lightGrid.z;++word) {
                uint mask=lightMasks.Load((offset+word)*4);
                [loop] while(mask!=0){
                    uint index=word*32+firstbitlow(mask);
                    mask&=mask-1u;
                    result+=localLighting(i.worldPosition,albedo,n,v,a2,metal,receiver,localSources[index],projectShadows);
                }
            }
        } else {
            [unroll] for (int k=0;k<4;++k) {
                if (lights[k].colorPower.w<=0) continue;
                LocalLight light;
                light.positionRange=lights[k].positionRange;
                light.colorPower=lights[k].colorPower;
                light.directionCutoff=lightDirections[k];
                light.cone=0;
                result+=localLighting(i.worldPosition,albedo,n,v,a2,metal,receiver,light,false);
            }
        }
    }
    if (backgroundFog.w > 0) {
        // Em Direct3D o plano próximo é clip.z = 0. Normalize o plano para
        // obter distância axial em metros, nas duas projeções e com a câmera rotacionada.
        float4 plane = float4(viewProjection[0].z, viewProjection[1].z, viewProjection[2].z, viewProjection[3].z);
        float depth = max(0.0, dot(plane, float4(i.worldPosition,1.0))) * rsqrt(max(dot(plane.xyz,plane.xyz),1e-16));
        float density = backgroundFog.w * depth;
        // A exponencial simples usa o coeficiente de densidade em base 2
        // da quadrática, convertido para exp pela raiz de ln(2).
        float visibilityFog = exp(ground.w < 0 ? -density * 0.832554611 : -density * density);
        if (ground.w > 0)
            visibilityFog = saturate((backgroundFog.w - depth) / max(.001, backgroundFog.w - (ground.w - 1)));
        result = lerp(backgroundFog.rgb, result, visibilityFog);
    }
    // O alvo FP16 não representa picos especulares acima deste valor.
    return float4(min(result,65504.0), diffuse.a);
}
// Materiais compostos usam PSMain. Para câmeras sem atlas local, a variante
// padrão elimina em compilação as leituras de profundidade e seus registradores.
float4 PSMain(Varying i) : SV_Target { return shadePixel(i,true); }
float4 PSNoLocalShadows(Varying i) : SV_Target { return shadePixel(i,false); }

// A cena é renderizada em ponto flutuante. A conversão para sRGB ocorre só
// na composição final. As sobreposições do jogo são desenhadas em seguida.
struct ScreenVertex {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};
ScreenVertex VSScreen(uint id : SV_VertexID) {
    ScreenVertex o;
    o.uv = float2((id << 1) & 2, id & 2);
    o.position = float4(o.uv * float2(2,-2) + float2(-1,1), 0, 1);
    return o;
}
float3 sceneSample(float2 uv) { return baseMap.SampleLevel(linearClamp, uv, 0).rgb; }
float3 glowSample(float2 uv) { return glowMap.SampleLevel(linearClamp, uv, 0).rgb; }

// SOMNIUM_GRADE_BEGIN
float3 brightRegion(float3 c) {
    float peak = max(max(c.r, c.g), c.b);
    float knee = max(0.02, glare.y * 0.4);
    float soft = clamp(peak - glare.y + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee);
    return c * (max(soft, peak - glare.y) / max(peak, 0.0001));
}
float3 extractGlow(float2 uv) {
    float2 d = screenTexel.xy;
    float3 a = brightRegion(sceneSample(uv-d));
    float3 b = brightRegion(sceneSample(uv+d));
    float3 c = brightRegion(sceneSample(uv+float2(-d.x,d.y)));
    float3 e = brightRegion(sceneSample(uv+float2(d.x,-d.y)));
#ifndef SOMNIUM_WEBGL
    // Limite apenas o pico isolado antes do desfoque. A segunda maior
    // amostra protege fontes extensas. Um fator por RGB preserva o matiz.
    float4 peaks = max(max(float4(a.r,b.r,c.r,e.r),float4(a.g,b.g,c.g,e.g)),
                       float4(a.b,b.b,c.b,e.b));
    float2 high = max(peaks.xy,peaks.zw), low = min(peaks.xy,peaks.zw);
    float second = max(min(high.x,high.y),max(low.x,low.y));
    float limit = max(4.0*max(1.0,glare.y),2.0*second);
    float4 weight = limit / max(limit,peaks);
    return (a*weight.x + b*weight.y + c*weight.z + e*weight.w) * 0.25;
#else
    return (a+b+c+e) * 0.25;
#endif
}
float3 blurGlow(float2 uv, float2 d) {
    d *= glare.z;
    float3 c = sceneSample(uv) * 0.227027;
    c += (sceneSample(uv+d*1.384615)+sceneSample(uv-d*1.384615)) * 0.316216;
    c += (sceneSample(uv+d*3.230769)+sceneSample(uv-d*3.230769)) * 0.070270;
    return c;
}
// Tons positivos clareiam e negativos escurecem, com cinza neutro em zero.
float3 splitSoftLight(float3 baseColor, float3 shift) {
    float3 zero = float3(0.0,0.0,0.0);
    return baseColor + min(shift,zero) * baseColor * (1.0-baseColor)
        + max(shift,zero) * (sqrt(baseColor)-baseColor);
}
// FXAA na cena linear antes da correção de cor. O contraste usa luminância
// perceptual, inclusive quando o alvo de ponto flutuante contém realces HDR.
float edgeLuma(float3 c) {
    float y = max(dot(c,float3(0.2126,0.7152,0.0722)),0.0);
    return sqrt(y / (1.0+y));
}
float3 smoothEdges(float2 uv, float3 original) {
    float2 d = screenTexel.xy;
    float nw = edgeLuma(sceneSample(uv-d));
    float ne = edgeLuma(sceneSample(uv+float2(d.x,-d.y)));
    float sw = edgeLuma(sceneSample(uv+float2(-d.x,d.y)));
    float se = edgeLuma(sceneSample(uv+d));
    float here = edgeLuma(original);
    float lo = min(here,min(min(nw,ne),min(sw,se)));
    float hi = max(here,max(max(nw,ne),max(sw,se)));
    if (hi-lo < max(0.035,hi*0.125)) return original;

    // Percorrer a tangente à borda. Evitar atravessar outra superfície
    // quando as amostras longas saem do intervalo de luminância local.
    float2 tangent = float2(sw+se-nw-ne,nw+sw-ne-se);
    float damping = max(0.01,(nw+ne+sw+se)*0.03125);
    float scale = min(abs(tangent.x),abs(tangent.y))+damping;
    float2 reach = clamp(tangent/scale,-6.0,6.0)*d;
    float3 narrow = (sceneSample(uv+reach/6.0)+sceneSample(uv-reach/6.0))*0.5;
    float3 wide = narrow*0.5+(sceneSample(uv+reach*0.5)+sceneSample(uv-reach*0.5))*0.25;
    float y = edgeLuma(wide);
    return (y < lo || y > hi) ? narrow : wide;
}
// Use a mesma transformação na cor e no contorno da seleção no editor.
float2 lensUV(float2 uv) {
    if (lens.y == 0.0 || max(radial.z,radial.w) <= 0.0) return uv;
    float2 zoomed = (uv - 0.5) / max(0.01,bloomTint.w) + 0.5;
    float2 offset = zoomed - radial.xy;
    return zoomed + offset * radial.zw * lens.y * dot(offset,offset) * 0.72;
}
// Separa a componente de cor do ajuste global W de cada roda.
float3 wheelBalance(float4 wheel, float strength) {
    float3 white = float3(1.0,1.0,1.0);
    float luma = dot(wheel.rgb,float3(0.2126,0.7152,0.0722));
    return (wheel.rgb-white*luma)*strength + white*wheel.w;
}
float3 compositeColor(float2 uv, float timeSeconds) {
    float2 delta = uv - 0.5;
    float d2 = dot(delta,delta);
    float2 p = lensUV(uv);
    float3 c = sceneSample(p);
    if (glare.w > 1.5) c = smoothEdges(p,c);
    if (lens.z > 0.0) {
        float2 splitUV = delta * d2 * lens.z * 0.075;
        c.r = sceneSample(p+splitUV).r;
        c.b = sceneSample(p-splitUV).b;
    }
    if (glare.x > 0.0)
        c += glowSample(p) * glare.x * bloomTint.rgb;
    c *= film.rgb * exp2(grade.x);
    c *= float3(1.0+0.36*grade.w,1.0-0.07*abs(grade.w),1.0-0.36*grade.w);
    c *= float3(1.0+0.15*balance.x,1.0-0.3*balance.x,1.0+0.15*balance.x);
    if (splitHighlights.w > 0.0) {
        float3 white = float3(1.0,1.0,1.0);
        float3 highlights = max(c-white,float3(0.0,0.0,0.0));
        float3 gammaColor = pow(clamp(c,0.0,1.0),white / 2.2);
        float brightness = clamp(dot(gammaColor,float3(0.2126,0.7152,0.0722))+splitShadows.w,0.0,1.0);
        gammaColor = splitSoftLight(gammaColor,splitShadows.rgb*(1.0-brightness));
        gammaColor = splitSoftLight(gammaColor,splitHighlights.rgb*brightness);
        c = pow(clamp(gammaColor,0.0,1.0),white*2.2) + highlights;
    }
    if (mixRed.w > 0.0) {
        c = max(float3(dot(mixRed.xyz,c),dot(mixGreen.xyz,c),dot(mixBlue.xyz,c)),float3(0.0,0.0,0.0));
    }
    if (grainSettings.y > 0.5) {
        float3 one = float3(1.0,1.0,1.0);
        float3 zero = float3(0.0,0.0,0.0);
        float3 lift = wheelBalance(liftGrade,0.15);
        float3 invGamma = one/max(one*0.05,one+wheelBalance(gammaGrade,0.8));
        float3 gain = max(zero,one+wheelBalance(gainGrade,0.8));
        c = min(one*65504.0,pow(max(zero,c*gain+lift),invGamma));
    }
    if (balance.y != 0.0) {
        float angle = balance.y * 3.14159265;
        float3 axis = float3(0.57735027,0.57735027,0.57735027);
        c = c*cos(angle) + cross(axis,c)*sin(angle) + axis*dot(axis,c)*(1.0-cos(angle));
    }
    float grey = dot(c,float3(0.2126,0.7152,0.0722));
    c = lerp(float3(grey,grey,grey),c,grade.z+1.0);
    c = max((c-0.18)*(grade.y+1.0)+0.18,float3(0.0,0.0,0.0));
    float3 curve = (c*(2.51*c+0.03))/(c*(2.43*c+0.59)+0.14);
    c = lerp(c,clamp(curve,0.0,1.0),film.w);
    float2 vignetteUV = delta - balance.zw;
    float startEdge = edgeColor.w > 0.0 ? 0.49 - edgeColor.w : 0.05;
    c = lerp(c,edgeColor.rgb,lens.x*smoothstep(startEdge,0.49,dot(vignetteUV,vignetteUV)));
    if(lens.w>0.0) {
        float2 pixel = floor(uv/screenTexel.xy);
        float noise = frac(52.982 * frac(dot(pixel,float2(0.06711,0.005837))+floor(timeSeconds*24.0)*0.013));
        float luma = clamp(dot(c,float3(0.2126,0.7152,0.0722)),0.0,1.0);
        c += (noise-0.5)*lens.w*0.12*(1.0-grainSettings.x*luma);
    }
    return c;
}
// SOMNIUM_GRADE_END

// URP LDR, grade neutra de 32 amostras por eixo.
// A interpolação bilinear do plano RG tem oito bits fracionários.
// A fatia B é combinada em ponto flutuante. Valores não negativos.
float3 somFloorHalf(float3 x) {
    uint3 h = f32tof16(x);
    return f16tof32(h - (uint3)(f16tof32(h) > x));
}
float3 somLdrKnot(float3 k) {
    // Limite observado também nas grades de 16 e 64 amostras.
    return min(253.0, round(255.0 * somFloorHalf(k / 31.0))) * (1.0 / 255.0);
}
float3 somLdrNeutral(float3 x) {
    float3 scaled = saturate(x) * 31.0;
    float3 cell = min(30.0, floor(scaled));
    float3 t = scaled - cell;
    t.xy = round(t.xy * 256.0) * (1.0 / 256.0);
    return somFloorHalf(lerp(somLdrKnot(cell), somLdrKnot(cell + 1.0), t));
}

float4 PSExtract(ScreenVertex i) : SV_Target { return float4(extractGlow(i.uv),1); }
float4 PSBlurX(ScreenVertex i) : SV_Target { return float4(blurGlow(i.uv,float2(screenTexel.z,0)),1); }
float4 PSBlurY(ScreenVertex i) : SV_Target { return float4(blurGlow(i.uv,float2(0,screenTexel.w)),1); }
float selectedAt(float2 uv) {
    return saturate((baseMap.SampleLevel(linearClamp,uv,0).a - 1.0)*0.25);
}
float4 PSComposite(ScreenVertex i) : SV_Target {
    float4 result;
    [branch] if (glare.w <= 0) result = baseMap.Load(int3(i.position.xy,0));
    // A grade LDR só se aplica ao perfil URP confirmado com os demais ajustes neutros.
    else if (grainSettings.z == 1.0 && grainSettings.w == 32.0 && glare.w == 1.0 && glare.x == 0.0 &&
        all(grade.yzw == 0.0) && all(lens == 0.0) && all(film.rgb == 1.0) &&
        film.w == 0.0 && all(balance.xy == 0.0) && mixRed.w == 0.0 &&
        splitHighlights.w == 0.0 && grainSettings.y == 0.0)
        result = float4(somLdrNeutral(sceneSample(i.uv) * exp2(grade.x)), 1);
    else result = float4(compositeColor(i.uv,eyeTime.w),1);
    // A Base já compôs todas as câmeras. Os realces do editor e a interface vêm depois.
    /*SOMNIUM_FULLSCREEN*/
    [branch] if (editorOptions.x == 1) {
        float2 uv = glare.w > 0 ? lensUV(i.uv) : i.uv;
        float center = selectedAt(uv);
        float2 d = screenTexel.xy * 1.15;
        float2 side = float2(d.x,-d.y);
        float4 corners = float4(selectedAt(uv-d),selectedAt(uv+d),selectedAt(uv+side),selectedAt(uv-side));
        float4 border = abs(center-corners);
        float edge = max(max(border.r,border.g),max(border.b,border.a));
        result = float4(lerp(result.rgb,float3(1,.325,.016),saturate(edge*1.35)),1);
    }
    return result;
}
