// SPDX-License-Identifier: MIT
// Execute da raiz da Somnium por scripts/d3d12.ps1 -Test.
#include "Renderer.h"
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <array>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cwchar>
#include <fstream>
#include <vector>

static void expect(bool ok, const char *step) {
    if (!ok) {
        std::fprintf(stderr, "%s: %ls\n", step, sg_error());
        std::exit(1);
    }
}

#include "SmokeLocalSpot.hpp"
#include "SmokeLocalPoint.hpp"
#include "SmokeLocalBudget.hpp"
#include "SmokeShadowCameras.hpp"
#include "SmokeShadowModes.hpp"

// Quadro de 401 x 212. O centro do pixel (200,106) coincide com o eixo da luz.
static void testHighlights(void *renderer, SGFrame scene, SGDraw plate) {
    constexpr int w=401, h=212, center=4*(106*w+200);
    constexpr float pi=3.14159265f;
    scene.shadow[3]=scene.backgroundFog[2]=0;
    scene.eyeTime[1]=-1.f/h;
    plate.flags=0;
    std::vector<uint8_t> image(w*h*4);
    auto render=[&](){
        expect(sg_render(renderer,&scene,&plate,1,0),"highlight test render");
        expect(sg_capture(renderer,image.data(),w,h,w*4),"highlight test capture");
        return int(image[center+2]);
    };
    auto perspective=[&](float eyeX){
        // Frustum assimétrico. O plano Z=0,75 permanece registrado pixel a
        // pixel durante o movimento. Só a direção de observação muda.
        const auto saved=scene;
        scene.eyeTime[0]=eyeX;
        auto m=scene.viewProjection;
        m[8]=-4*eyeX; m[9]=-4*scene.eyeTime[1]; m[10]=m[11]=-4;
        m[12]=3*eyeX; m[13]=3*scene.eyeTime[1]; m[14]=3.75f; m[15]=4;
        int value=render();
        scene=saved;
        return value;
    };
    auto srgb=[](float v) {
        return int(255.f*(v<=.0031308f ? 12.92f*v : 1.055f*std::pow(v,1.f/2.4f)-.055f)+.5f);
    };
    // Incidência normal, rugosidade 1. A parcela especular vale F0 / (4 pi).
    scene.sunPower[3]=pi*.5f;
    plate.surface[0]=1;
    const int dielectric=render();
    plate.emissionMetal[3]=.5f;
    const int mixed=render();
    scene.sunPower[3]=0;
    auto &point=scene.lights[0];
    point.positionRange[1]=scene.eyeTime[1];
    point.positionRange[2]=plate.world[14]+1;
    point.colorPower[0]=1;
    point.colorPower[3]=pi*.5f;
    expect(render()==mixed,"direct BRDF shared by sun and point light");
    // Distância 1 do centro. O alcance é radial e termina sem energia residual.
    point.positionRange[3]=2;
    const int inside=render();
    point.positionRange[3]=1.05f;
    const int nearLimit=render();
    point.positionRange[3]=1;
    const int atLimit=render();
    point.positionRange[3]=.99f;
    const int outside=render();
    std::printf("Point range sRGB: unlimited %d / 2 %d / 1.05 %d / 1 %d / 0.99 %d\n",
                mixed,inside,nearLimit,atLimit,outside);
    expect(mixed>inside && inside>nearLimit && nearLimit>0 && !atLimit && !outside,"point range fade");
    point={};
    scene.sunPower[3]=pi*.5f;
    plate.emissionMetal[3]=1;
    const int conductor=render();
    plate.emissionMetal[3]=0;
    scene.sunPower[3]=pi;
    scene.sunDirection[0]=-10;
    const int grazing=perspective(2.5f);
    scene.sunDirection[2]=0;
    expect(render()==0,"tangent illumination is dark");
    scene.sunDirection[2]=-1;
    expect(render()==0,"back illumination is dark");
    scene.sunDirection[2]=1;
    scene.sunDirection[0]=0;
    plate.emissionMetal[3]=1;
    scene.sunPower[3]=.00001f;
    plate.surface[0]=0;
    const int mirror=render();
    plate.surface[0]=.045f;
    expect(render()==mirror,"finite GGX roughness floor");
    plate.surface[0]=.06f;
    const int polished=render();
    plate.surface[0]=.09f;
    const int satin=render();
    std::printf("PBR sRGB: dielectric %d mixed %d metal %d grazing %d / GGX %d %d %d\n",
                dielectric,mixed,conductor,grazing,mirror,polished,satin);
    const float cosine=1.f/std::sqrt(101.f);
    const float fresnel=.04f+.96f*std::pow(1-cosine,5.f);
    expect(std::abs(dielectric-srgb(.485f))<=1 && std::abs(mixed-srgb(.185f))<=1 &&
           std::abs(conductor-srgb(.125f))<=1,"Fresnel at normal incidence");
    expect(std::abs(grazing-srgb(cosine*(1-fresnel)+.25f*fresnel))<=2,"grazing Fresnel");
    expect(std::abs(mirror-srgb(.00001f/(4*pi*std::pow(.045f,4.f))))<=2 &&
           mirror>polished && polished>satin,"GGX smooth peak ordering");
    plate.surface[0]=.35f;
    scene.sunPower[3]=.04f;
    const int onAxis=render();
    const int offAxis=image[center+80*4+2];
    std::printf("Orthographic sRGB: center %d / +80 px %d\n",onAxis,offAxis);
    expect(onAxis>100 && onAxis==offAxis,"orthographic parallel view rays");
    SGVolume exposure{};
    exposure.film[0]=exposure.film[1]=exposure.film[2]=exposure.glare[3]=1;
    exposure.grade[0]=-17;
    expect(sg_volume(renderer,&exposure),"reduce exposure");
    plate.surface[0]=0;
    scene.sunPower[3]=128;
    expect(std::abs(render()-srgb(65504.f/131072.f))<=2,"finite FP16 highlight after exposure");
    expect(sg_volume(renderer,nullptr),"reset exposure");

    // Normais unitárias inclinadas em sentidos opostos. O último mip tem
    // a mesma direção de uma normal plana, mas conserva a dispersão em Z.
    std::array<uint8_t,4*4*4> normals{};
    for(int i=0;i<16;i++){
        normals[i*4]=250;
        normals[i*4+1]=128;
        normals[i*4+2]=(i%2) ? 163 : 92;
        normals[i*4+3]=255;
    }
    const uint8_t flat[]={255,128,128,255};
    expect(sg_texture_data(renderer,54,normals.data(),4,4,16) &&
           sg_texture_data(renderer,55,flat,1,1,4),"normal variance textures");
    plate.flags=SG_DetailMaps|SG_Wrap;
    plate.uvTransform[0]=plate.uvTransform[1]=1024;
    plate.surface[0]=.12f;
    plate.velocityGravity[0]=54;
    plate.endColor[0]=1;
    scene.sunPower[3]=.01f;
    const int steady=perspective(0);
    int shifted=steady, maxJump=0;
    for(int i=1;i<=8;++i){
        int next=perspective(.025f*i/8);
        maxJump=std::max(maxJump,std::abs(next-shifted));
        shifted=next;
    }
    plate.velocityGravity[0]=55;
    const int smooth=perspective(0);
    plate.velocityGravity[0]=54;
    plate.endColor[0]=0;
    render();
    const auto disabled=image;
    plate.flags=0;
    render();
    expect(disabled==image,"zero normal strength keeps original BRDF");
    std::printf("Minified normal sRGB: %d to %d / max step %d / flat %d\n",steady,shifted,maxJump,smooth);
    expect(steady>30 && steady<65 && maxJump<=3 && smooth>245,"normal variance filters moving highlight only");

    plate.endColor[0]=1;
    plate.emissionMetal[3]=.5f;
    plate.color[0]=.25f;
    plate.emissionMetal[0]=.25f;
    // Assinatura para comparar os quadros de controle antes/depois no mesmo adaptador.
    uint32_t signature=2166136261u;
    auto record=[&](){
        for(auto byte:image) signature=(signature^byte)*16777619u;
    };
    for(UINT mode : {SG_Unlit,SG_DebugAlbedo,SG_DebugNormals,SG_DebugMetal,
                     SG_DebugRoughness,SG_DebugUV,SG_DebugDepth}){
        plate.flags=SG_DetailMaps|SG_Wrap|mode;
        const int value=render();
        record();
        const auto lit=image;
        scene.sunPower[3]=0;
        render();
        expect(lit==image,"debug and unlit unaffected by lighting");
        scene.sunPower[3]=64;
        if(mode==SG_DebugRoughness) expect(std::abs(value-srgb(.12f))<=1,"authored roughness");
        if(mode==SG_DebugMetal) expect(std::abs(value-srgb(.5f))<=1,"authored metal");
        if(mode==SG_DebugAlbedo || mode==SG_Unlit)
            expect(std::abs(value-srgb(.25f))<=1,"unlit and albedo stay linear");
    }
    plate.flags=SG_Unlit|SG_UnlitEmission;
    expect(std::abs(render()-srgb(.5f))<=1,"unlit emission");
    record();
    plate.flags=SG_Unlit|SG_Point|SG_Alpha;
    plate.texture=42;
    plate.uvTransform[0]=plate.uvTransform[1]=1;
    plate.color[3]=.5f;
    render();
    const auto sprite=image;
    record();
    scene.sunPower[3]=0;
    render();
    expect(sprite==image,"point-filtered 2D sprite ignores sun");
    const int greenA=image[center+4*2+1], greenB=image[center+4*6+1];
    expect(std::min(greenA,greenB)==0 && std::abs(std::max(greenA,greenB)-srgb(.5f))<=1,
           "sprite keeps alternating texels and alpha blend");
    std::printf("Unlit / emission / debug / 2D BGRA: %08x\n",signature);

    // Uma fonte cobre uma das quatro amostras do bloom. A maior cobre todas.
    plate.flags=SG_Unlit;
    plate.texture=0;
    plate.color[0]=64;
    plate.color[1]=plate.color[2]=0;
    plate.color[3]=1;
    plate.world[0]=1.f/(.65f*w);
    plate.world[5]=2.f/(.65f*h);
    plate.world[12]=2.f/w;
    plate.world[13]=-2.f/h;
    SGVolume post{};
    post.film[0]=post.film[1]=post.film[2]=1;
    post.glare[0]=.5f;
    post.glare[1]=post.glare[2]=post.glare[3]=1;
    expect(sg_volume(renderer,&post),"HDR peak bloom");
    const int halo=center+4*12+2;
    render();
    const int isolated=image[halo];
    expect(image[center+4+2]==255 && image[halo-1]==0,"isolated red source");
    plate.world[0]*=3;
    plate.world[5]*=2;
    plate.world[12]=plate.world[13]=0;
    render();
    const int broad=image[halo];
    expect(sg_volume(renderer,nullptr),"reset peak bloom");
    render();
    expect(!image[halo] && image[center+2]==255,"bloom disabled has no halo");
    std::printf("Bloom sRGB at +12 px: isolated %d broad %d\n",isolated,broad);
    expect(isolated>0 && isolated<35 && broad>145 && broad<185,"suppress isolated HDR outlier only");
}

static void test(HWND window, int warp) {
    auto *renderer = sg_create(window, L"shaders/d3d12", warp);
    expect(renderer, "sg_create");
    expectShadowSources(renderer,-1,-1,-1,"no shadow selected before the first draw");
    expect(sg_shadow_source(nullptr,0)==-1 && sg_shadow_source(renderer,-1)==-1 &&
           sg_shadow_source(renderer,3)==-1,"invalid shadow diagnostic query");
    std::printf("D3D12 %ls\n", sg_adapter(renderer));
    if (warp)
        expect(std::wcsstr(sg_adapter(renderer), L"WARP"), "WARP");
    const SGVertex quad[] = {
        {{-.65f, -.65f, 0}, {0, 0, 1}, {0, 1}, {1, 1, 1, 1}},
        {{-.65f, .65f, 0}, {0, 0, 1}, {0, 0}, {1, 1, 1, 1}},
        {{.65f, .65f, 0}, {0, 0, 1}, {1, 0}, {1, 1, 1, 1}},
        {{.65f, -.65f, 0}, {0, 0, 1}, {1, 1}, {1, 1, 1, 1}},
    };
    const uint32_t indices[] = {0, 1, 2, 2, 3, 0};
    const uint32_t invalid[] = {0, 1, 5};
    expect(!sg_mesh(renderer, 1, quad, 4, invalid, 3), "indice invalido");
    expect(sg_mesh(renderer, 1, quad, 4, indices, 6), "sg_mesh");
    SGFrame frame{};
    frame.eyeTime[2] = 1;
    frame.backgroundFog[2] = 1;
    for (int i = 0; i < 16; i += 5)
        frame.viewProjection[i] = 1;
    frame.sunDirection[2] = 1;
    frame.sunPower[0] = frame.sunPower[1] = frame.sunPower[2] = 1;
    frame.sunPower[3] = 3;
    frame.shadow[3] = 2;
    SGDraw front{};
    front.mesh = 1;
    front.texture = 42;
    front.flags = SG_Unlit | SG_CastShadow;
    for (int i = 0; i < 16; i += 5)
        front.world[i] = 1;
    front.world[14] = .25f;
    front.color[0] = front.color[1] = front.color[2] = front.color[3] = 1;
    front.uvTransform[0] = front.uvTransform[1] = 1;
    front.surface[0] = .5f;
    auto back = front;
    back.world[14] = .75f;
    back.texture = 0;
    SGDraw draws[] = {front, back};
    for (int i = 0; i < 12; ++i) {
        int w = i < 7 ? 317 : 401, h = i < 7 ? 193 : 212;
        expect(sg_resize(renderer, w, h), "resize");
        uint8_t red[] = {0, 0, 244, 255}, green[] = {0, 200, 0, 255};
        expect(sg_texture(renderer, 42, i % 2 == 0 ? red : green, 1, 1, 4), "texture");
        expect(sg_render(renderer, &frame, draws, 2, 0), "render");
        if (i < 5)
            continue;
        std::vector<uint8_t> bytes(w * h * 4);
        expect(!sg_capture(renderer, bytes.data(), w, h, w * 4 - 1), "stride");
        expect(sg_capture(renderer, bytes.data(), w, h, w * 4), "capture");
        size_t point = 4 * (w * (h / 2) + w / 2);
        std::printf("%dx%d | BGRA %d %d %d %d\n", w, h, bytes[point], bytes[point + 1], bytes[point + 2],
                    bytes[point + 3]);
        expect(bytes[0] == 255 && bytes[1] == 0 && bytes[2] == 0, "background");
        expect(bytes[point] == 0 && bytes[point + 3] == 255, "depth");
        if (i == 5)
            std::printf("edge coverage | B %d, G %d\n", bytes[4 * (w * (h / 2) + 55)],
                        bytes[4 * (w * (h / 2) + 55) + 1]);
        expect(i % 2 == 0 ? bytes[point + 2] >= 243 && bytes[point + 1] == 0
                          : bytes[point + 1] >= 199 && bytes[point + 2] == 0, "color");
    }
    std::printf("GPU timestamps: %.5f ms\n", sg_gpu_milliseconds(renderer));
    expect(sg_gpu_milliseconds(renderer) >= 0, "GPU timing");
    {
        // A base deixa um quadrado vermelho na frente de um quadrado verde,
        // menor e mais distante. A sobreposição decide se a profundidade vale.
        constexpr int w=401, h=212;
        const int mid=4*(w*(h/2)+w/2), ring=mid+4*88;
        auto a=front, b=back;
        a.texture=0;
        a.color[1]=a.color[2]=0;
        b.color[0]=b.color[2]=0;
        b.world[0]=b.world[5]=.5f;
        auto second=frame;
        second.backgroundFog[2]=0;
        second.backgroundFog[0]=1;
        std::vector<uint8_t> pixels(w*h*4);
        expect(!sg_render_camera(renderer,&frame,&a,1,1,2,1,0),"missing stack base");
        expect(!sg_render_camera(renderer,&frame,&a,1,0,10,1,0),"stack limit");
        for (int clear : {0,1,0,1}) {
            expect(sg_render_camera(renderer,&frame,&a,1,0,2,1,0),"base camera");
            expect(!sg_capture(renderer,pixels.data(),w,h,w*4),"reject partial capture");
            expect(!sg_render_camera(renderer,&second,&b,1,1,3,clear,0),"reject changed length");
            expect(sg_render_camera(renderer,&second,&b,1,1,2,clear,0),"overlay camera");
            expect(sg_capture(renderer,pixels.data(),w,h,w*4),"capture camera stack");
            expect(pixels[0]==255 && !pixels[2],"overlay preserves sky");
            expect(pixels[ring+2]==255 && !pixels[ring+1],"overlay preserves base");
            expect(pixels[mid+(clear ? 1 : 2)]==255 && !pixels[mid+(clear ? 2 : 1)],"stack depth");
        }
        for(int i=0;i<9;++i)
            expect(sg_render_camera(renderer,&frame,i?nullptr:&a,i?0:1,i,9,0,0),"eight empty overlays");
        expect(sg_capture(renderer,pixels.data(),w,h,w*4) && pixels[mid+2]==255,"camera limit");
        expect(sg_render_camera(renderer,&frame,&b,1,0,2,1,0),"interrupted stack");
        expect(sg_render(renderer,&frame,&a,1,0),"restart after interruption");
        expect(sg_capture(renderer,pixels.data(),w,h,w*4) && pixels[mid+2]==255,"reset after stack");
        expect(!sg_render_camera(renderer,&second,&b,1,1,2,1,0),"stale continuation");
        std::puts("Camera stack: HDR, clearDepth, order, recovery, eight overlays OK");
    }
    {
        // Uma malha oculta não deve atravessar a superfície dianteira. Um
        // sprite precisa respeitar o recorte da textura até na máscara.
        constexpr int w=401, h=212;
        const int mid=4*(w*(h/2)+w/2);
        auto shot=[&](const SGDraw *parts,int count) {
            std::vector<uint8_t> pixels(w*h*4);
            expect(sg_render(renderer,&frame,parts,count,0),"render selection");
            expect(sg_capture(renderer,pixels.data(),w,h,w*4),"capture selection");
            return pixels;
        };
        const auto plain=shot(draws,2);
        SGDraw objects[]={front,back};
        objects[1].flags |= SG_Selected;
        expect(shot(objects,2)==plain,"selection occlusion");
        objects[1]=back;
        objects[0].flags |= SG_Selected;
        const auto selected=shot(objects,2);
        int changed=0;
        for(int p=0;p<w*h*4;p+=4) {
            if(plain[p+2]!=selected[p+2]) ++changed;
            expect(selected[p+3]==255,"opaque editor composite");
        }
        expect(changed>550 && changed<5800,"selection limited to contour");
        expect(plain[mid]==selected[mid] && plain[mid+1]==selected[mid+1] &&
               plain[mid+2]==selected[mid+2],"preserve selected material");
        expect(shot(draws,2)==plain,"clear selection");
        // Os índices deste quad são horários. A máscara e a escrita de
        // profundidade devem obedecer ao mesmo lado que a cor.
        objects[0].flags |= SG_CullFront;
        expect(shot(objects,2)==selected,"front cull keeps clockwise contour");
        objects[0].flags = front.flags | SG_Selected | SG_CullBack;
        expect(shot(objects,2)==shot(&back,1),"back cull leaves no depth or contour");
        objects[0].world[0] = -1;
        expect(shot(objects,2)==selected,"mirrored winding keeps counterclockwise contour");
        objects[0] = front;
        objects[0].flags |= SG_Selected;
        uint8_t split[]={0,200,0,255,0,200,0,0};
        expect(sg_texture(renderer,43,split,2,1,8),"sprite cutout");
        objects[0].texture=43;
        objects[0].flags|=SG_Point|SG_Alpha;
        auto mask=shot(objects,1);
        expect(mask[mid+2]>195 && mask[mid+4*50+2]==0 && mask[mid+4*50]==255,
               "selection respects transparent pixels");
        std::printf("Selection contour: %d pixels, depth, material, alpha and reset OK\n",changed);
    }
    std::vector<SGDraw> copies(256,back);
    for(int i=0;i<256;++i) {
        auto &draw=copies[i];
        draw.world[0]=.075f;
        draw.world[5]=(i&1)?-.085f:.085f;
        draw.world[12]=((i%16)-7.5f)/8;
        draw.world[13]=((i/16)-7.5f)/8;
        draw.color[0]=(i%16)/15.f;
        draw.color[1]=(i/16)/15.f;
        draw.color[2]=.15f;
    }
    std::vector<uint8_t> many(401*212*4), single(many.size());
    expect(sg_instancing(renderer,0),"disable instancing");
    expect(sg_render(renderer,&frame,copies.data(),256,0),"reference render");
    expect(sg_capture(renderer,many.data(),401,212,401*4),"reference readback");
    expect(sg_batches(renderer,0)==256&&sg_batches(renderer,1)==256,"reference submissions");
    expect(sg_instancing(renderer,1),"enable instancing");
    expect(sg_render(renderer,&frame,copies.data(),256,0),"instanced render");
    expect(sg_capture(renderer,single.data(),401,212,401*4),"instance readback");
    expect(sg_batches(renderer,0)==1&&sg_batches(renderer,1)==1,"one batch each for color and shadow");
    expect(many==single,"instance pixels match");
    expect(single[4*(205*401+389)+2]>245&&single[4*(6*401+12)+2]<10,"separate instance attributes");
    copies[127].surface[0]=.91f;
    expect(sg_render(renderer,&frame,copies.data(),256,0)&&sg_batches(renderer,0)==3,"roughness split");
    copies[127].surface[0]=back.surface[0];
    for(auto &draw:copies)draw.flags|=SG_Alpha;
    expect(sg_render(renderer,&frame,copies.data(),256,0)&&sg_batches(renderer,0)==256,"alpha order preserved");
    std::puts("256 instances / 1 color + 1 shadow / pixel identity OK");
    {
        auto probe=frame;
        probe.sunDirection[0]=4;
        auto receiver=back,caster=back;
        receiver.flags=0;
        receiver.world[14]=.15f;
        caster.world[12]=2.4f;
        SGDraw pair[]={receiver,caster};
        auto snapshot=[&](const SGDraw* group,int count){
            expect(sg_render(renderer,&probe,group,count,0),"frustum render");
            std::vector<uint8_t> image(401*212*4);
            expect(sg_capture(renderer,image.data(),401,212,401*4),"frustum capture");
            return image;
        };
        expect(sg_frustum(renderer,0),"disable frustum");
        auto reference=snapshot(pair,2);
        expect(sg_batches(renderer,0)==2&&sg_culled(renderer)==0,"frustum reference");
        expect(sg_frustum(renderer,1),"enable frustum");
        auto seen=snapshot(pair,2);
        expect(reference==seen&&sg_culled(renderer)==1&&sg_batches(renderer,0)==1&&sg_batches(renderer,1)==1,
               "shadow caster outside the view");
        auto noCaster=snapshot(pair,1);
        const auto middle=4*(106*401+200);
        expect(noCaster[middle]>seen[middle]+35,"off-camera shadow darkens receiver");
        // The lower map edge crosses row 148.4. The caster covers both sides.
        probe.shadow[1]=1.6f;
        auto border=snapshot(pair,2);
        auto red=[&](int row){ return 4*(row*401+200)+2; };
        std::printf("Shadow edge (sRGB): %u %u %u %u %u\n",
                    border[red(136)],border[red(140)],border[red(143)],border[red(146)],border[red(149)]);
        expect(border[red(136)]==seen[red(136)] && border[red(149)]==noCaster[red(149)],
               "shadow interior and outside unchanged");
        expect(border[red(136)]+8<border[red(140)] && border[red(140)]+8<border[red(143)] &&
               border[red(143)]+8<border[red(146)] && border[red(146)]<=noCaster[red(146)],
               "gradual shadow coverage at map edge");
        pair[0].flags=SG_NoReceive;
        expect(snapshot(pair,2)==noCaster,"shadow bypass at map edge");
        pair[0]=receiver;
        probe.shadow[1]=0;
        pair[1].flags = caster.flags | SG_CullBack;
        expect(snapshot(pair,2)==noCaster,"clockwise shadow culled");
        pair[1].flags = caster.flags | SG_CullFront;
        expect(snapshot(pair,2)==seen,"clockwise shadow retained");
        // Um oclusor a 0,005 do receptor e uma superfície sem outros
        // oclusores sob sol rasante exercitam os dois extremos do bias.
        auto contact=receiver;
        contact.world[14]+=.005f;
        contact.world[0]=contact.world[5]=.5f;
        contact.flags=SG_CastShadow;
        SGDraw closePair[]={receiver,contact};
        probe.sunDirection[0]=0;
        const auto closeShadow=snapshot(closePair,2);
        probe.sunDirection[0]=1;
        probe.sunDirection[1]=8;
        const auto clean=snapshot(&receiver,1);
        auto grazingPlate=receiver;
        grazingPlate.flags=SG_CastShadow;
        int acne=0;
        for(int hard:{0,1}) for(int step=0;step<4;++step){
            probe.sunDirection[3]=2.f*hard;
            probe.shadow[0]=step/1024.f;
            const auto self=snapshot(&grazingPlate,1);
            for(int row=60;row<150;row++)for(int col=100;col<300;col++){
                const int channel=(401*row+col)*4;
                acne=std::max(acne,int(clean[channel])-self[channel]);
            }
        }
        std::printf("Contact sRGB %u / maximum grazing self-shadow error %d\n",closeShadow[middle],acne);
        expect(!closeShadow[middle] && closeShadow[middle+100*4]>200,"contact without detached shadow");
        expect(acne<=1,"stable grazing plane through subtexel shadow motion");
        probe.sunDirection[3]=0;
        probe.shadow[0]=probe.sunDirection[1]=0;
        probe.sunDirection[0]=4;
        probe.shadow[3]=0;
        std::vector<SGDraw> sides(6,receiver);
        sides[0].world[12]=-3; sides[1].world[12]=3;
        sides[2].world[13]=-3; sides[3].world[13]=3;
        sides[4].world[14]=-.01f; sides[5].world[14]=1.01f;
        snapshot(sides.data(),int(sides.size()));
        expect(sg_culled(renderer)==6&&sg_batches(renderer,0)==0,"all six clip planes");
        auto edge=receiver;
        edge.world[12]=1.25f; edge.world[0]=-.8f; edge.world[4]=.31f;
        sides.insert(sides.begin()+2,edge);
        sides.insert(sides.begin()+4,receiver);
        auto visible=snapshot(sides.data(),int(sides.size()));
        expect(sg_culled(renderer)==6&&sg_batches(renderer,0)==1,"compact visible instances across hidden ranges");
        expect(sg_frustum(renderer,0),"disable frustum");
        expect(visible==snapshot(sides.data(),int(sides.size())),"clipped pixel identity");
        expect(sg_frustum(renderer,1),"enable frustum");
        auto hud=receiver;
        hud.world[12]=5;
        hud.flags=SG_Overlay|SG_Unlit;
        sides.push_back(hud);
        snapshot(sides.data(),int(sides.size()));
        expect(sg_culled(renderer)==6&&sg_batches(renderer,0)==2,"HUD preserved");
        auto morph=receiver;
        morph.mesh=83;
        SGVertex displaced[4];
        for(int j=0;j<4;++j){displaced[j]=quad[j];displaced[j].position[0]+=4;}
        expect(sg_mesh(renderer,83,displaced,4,indices,6),"offscreen mesh");
        snapshot(&morph,1);
        expect(sg_culled(renderer)==1,"local bounds away from origin");
        expect(sg_mesh(renderer,83,quad,4,indices,6),"updated mesh");
        snapshot(&morph,1);
        expect(sg_culled(renderer)==0,"update animated bounds");
        std::puts("Frustum / six planes / compaction / offscreen shadow / HUD / dynamic bounds OK");
    }
    // Um tabuleiro minúsculo na tela deve produzir um cinza linear uniforme.
    std::array<uint32_t, 64 * 32> board{};
    for (size_t i = 0; i < board.size(); ++i)
        board[i] = (i + i / 64) % 2 ? 0xffffffff : 0xff000000;
    expect(sg_texture(renderer, 42, reinterpret_cast<uint8_t *>(board.data()), 64, 32, 256), "mips");
    front.flags = SG_Unlit | SG_Wrap;
    front.uvTransform[0] = front.uvTransform[1] = 256;
    expect(sg_render(renderer, &frame, &front, 1, 0), "filter");
    std::vector<uint8_t> pixels(401 * 212 * 4);
    expect(sg_capture(renderer, pixels.data(), 401, 212, 401 * 4), "capture mips");
    for (int i = 130; i < 270; ++i) {
        auto value = pixels[(401 * 107 + i) * 4];
        expect(value >= 186 && value <= 190, "sRGB mipmaps");
    }
    std::puts("sRGB mipmaps OK");
    {
        auto probe=frame;
        probe.shadow[3]=probe.sunPower[3]=0;
        auto plate=back;plate.flags=0;
        auto captureLight=[&](){
            expect(sg_render(renderer,&probe,&plate,1,0),"render light tiles");
            std::vector<uint8_t> img(pixels.size());
            expect(sg_capture(renderer,img.data(),401,212,401*4),"capture light tiles");
            return img;
        };
        std::array<SGLocalLight,256> sources{};
        for(int i=0;i<4;i++){
            auto &light=sources[i];
            light.positionRange[0]=(i%2-.5f)*.8f;
            light.positionRange[1]=(i/2-.5f)*.8f;
            light.positionRange[2]=.94f;
            light.positionRange[3]=.38f;
            light.colorPower[i%3]=1.f;
            light.colorPower[3]=.19f;
            for(int j=0;j<4;j++){
                probe.lights[i].positionRange[j]=light.positionRange[j];
                probe.lights[i].colorPower[j]=light.colorPower[j];
            }
        }
        const auto direct=captureLight();
        expect(sg_lights(renderer,sources.data(),4),"enable light tiles");
        auto grid=captureLight();
        int difference=0,lit=0;
        for(size_t i=0;i<grid.size();i++) {
            difference=std::max(difference,std::abs(int(direct[i])-int(grid[i])));
            if((i&3)!=3 && grid[i]>50)lit++;
        }
        expect(difference<=1&&lit>8000,"direct vs tiled lights");
        expect(sg_light_cells(renderer)>0&&sg_light_cells(renderer)<4*13*7,"light grid narrowed");
        int cells=sg_light_cells(renderer);
        for(int i=4;i<256;i++){
            sources[i]=sources[0];sources[i].positionRange[0]=float(10+i);
        }
        expect(sg_lights(renderer,sources.data(),256),"256 light sources");
        expect(captureLight()==grid && sg_light_cells(renderer)==cells,"252 invisible lights skipped");
        expect(!sg_lights(renderer,sources.data(),257),"reject light overflow");
        for(auto &l:sources){l=sources[0];l.positionRange[0]=l.positionRange[1]=0;l.colorPower[3]=.00045f;}
        expect(sg_lights(renderer,sources.data(),256),"overlapping 256");
        auto bright=captureLight();
        size_t at=(401*106+200)*4+2;
        expect(sg_lights(renderer,sources.data(),128),"overlapping 128");
        auto softer=captureLight();
        expect(bright[at]>softer[at]+18&&softer[at]>65,"all 8 mask words contribute");
        sources[255].colorPower[3]=.18f;
        sources[255].colorPower[0]=0;sources[255].colorPower[1]=1;
        sources[255].directionCutoff[2]=-1;
        sources[255].directionCutoff[3]=.75f;
        sources[255].cone[0]=.93f;
        expect(sg_lights(renderer,sources.data(),256),"spot in final mask");
        auto spot=captureLight();
        expect(spot[at-1]>90,"last bit in word 8");
        sources[255].directionCutoff[2]=1;
        expect(sg_lights(renderer,sources.data(),256),"inverted spot");
        expect(captureLight()[at-1]==0,"spot outside cone");
        expect(sg_lights(renderer,nullptr,0),"disable tiled lights");
        expect(captureLight()==direct&&sg_light_cells(renderer)==0,"direct lighting restored");
        std::printf("Tiled lights 256 / visible pairs %d / max pixel delta %d OK\n",cells,difference);
    }
    {
        const uint8_t normal[]={128,128,255,255};  // +X no espaço da tangente
        const uint8_t orm[]={192,64,128,255};      // B metal 75%, G rugosidade 25%, R oclusão 50%
        const uint8_t emission[]={7,21,130,255};
        expect(sg_texture_data(renderer,51,normal,1,1,4),"normal data");
        expect(sg_texture_data(renderer,52,orm,1,1,4),"ORM data");
        expect(sg_texture(renderer,53,emission,1,1,4),"emission data");
        auto mapped=back;
        mapped.surface[0]=mapped.emissionMetal[3]=1;
        mapped.velocityGravity[0]=51;
        mapped.velocityGravity[1]=mapped.velocityGravity[2]=52;
        mapped.velocityGravity[3]=53;
        mapped.endColor[0]=mapped.endColor[1]=1;
        auto probe=frame;
        probe.shadow[3]=probe.sunPower[3]=0;
        auto channel=[&](UINT mode,int c){
            mapped.flags=SG_DetailMaps|mode;
            expect(sg_render(renderer,&probe,&mapped,1,0),"material render");
            expect(sg_capture(renderer,pixels.data(),401,212,401*4),"material capture");
            return int(pixels[(401*107+200)*4+c]);
        };
        expect(channel(SG_DebugNormals,2)>250 && std::abs(channel(SG_DebugNormals,0)-188)<4,"tangent frame");
        expect(std::abs(channel(SG_DebugRoughness,1)-137)<3 && std::abs(channel(SG_DebugMetal,0)-225)<3,"linear material channels");
        mapped.emissionMetal[0]=mapped.emissionMetal[1]=mapped.emissionMetal[2]=1;
        for (int c=0;c<3;c++) expect(std::abs(channel(0,c)-emission[c])<3,"sRGB emission");
        mapped.emissionMetal[0]=mapped.emissionMetal[1]=mapped.emissionMetal[2]=mapped.emissionMetal[3]=0;
        probe.skyPower[0]=probe.ground[0]=1;
        probe.skyPower[3]=3.14159265f;
        expect(std::abs(channel(0,2)-188)<3,"red occlusion channel");
        mapped.endColor[1]=0;
        expect(channel(0,2)>250,"occlusion strength");
        auto pair=std::array{mapped,mapped};
        expect(sg_render(renderer,&probe,pair.data(),2,0)&&sg_batches(renderer,0)==1,"mapped instances");
        pair[1].velocityGravity[2]=51;
        expect(sg_render(renderer,&probe,pair.data(),2,0)&&sg_batches(renderer,0)==2,"instance map separation");
        mapped.velocityGravity[0]=53;
        expect(!sg_render(renderer,&probe,&mapped,1,0),"reject sRGB normal");
        mapped.velocityGravity[0]=10001;
        expect(!sg_render(renderer,&probe,&mapped,1,0),"reject missing map");
        std::puts("PBR tangent normal / linear ORM / sRGB emission / instancing OK");
    }
    testHighlights(renderer,frame,back);
    testLocalSpot(renderer,frame,back);
    testLocalPrecision(renderer,frame,back);
    testLocalBatch(renderer,frame,back);
    testShadowStrength(renderer,frame,back);
    testShadowFilter(renderer,frame,back);
    testLocalPoint(renderer,frame,back);
    testLocalBudget(renderer,frame,back);
    testShadowCameras(renderer,frame,back);
    testShadowModes(renderer,frame,back);
    {
        // A tabela de sprites compartilha o SRV, mas possui faixas independentes.
        const SGSpriteLight lamp={{0,0,.5f,1},{.5f,0,0,1},{0,1,3.1415927f,3.1415927f},{0,.25f,0,0}};
        std::array<SGSpriteLight,9> group;
        group.fill(lamp);
        auto sprite=back;
        sprite.flags=SG_Unlit|SG_SpriteLit;
        auto range=[&](float first,float count) {
            sprite.surface[2]=first;
            sprite.surface[3]=count;
            return sg_render(renderer,&frame,&sprite,1,0);
        };
        expect(!sg_sprite_lights(renderer,nullptr,1) && !range(0,1),"reject missing sprite lights");
        expect(sg_sprite_lights(renderer,group.data(),int(group.size())),"upload sprite lights");
        expect(!range(0,9) && !range(8,2) && !range(.5f,1) && !range(0,0),"reject invalid sprite ranges");
        expect(range(8,1) && sg_capture(renderer,pixels.data(),401,212,401*4),"last sprite light");
        const int center=(401*106+200)*4;
        expect(std::abs(pixels[center+2]-188)<=2 && std::abs(pixels[center+1]-137)<=2 &&
               !pixels[center],"local plus global sprite irradiance");
        expect(sg_sprite_lights(renderer,nullptr,0) && !range(0,1),"discard stale sprite ranges");
        std::puts("Sprite lights / ranges / linear sum / reset OK");
    }
    constexpr char green[] = "float4 PSMain():SV_Target{return float4(0,1,0,1);}";
    expect(sg_surface(renderer, 1, green, sizeof(green)-1), "compile variant");
    front.program = 1;
    for (UINT mode : {UINT(0), UINT(SG_Alpha), UINT(SG_Alpha | SG_AlphaWrite)}) {
        front.flags = SG_Unlit | mode;
        expect(sg_render(renderer, &frame, &front, 1, 0), "draw variant");
        expect(sg_capture(renderer, pixels.data(), 401, 212, 401 * 4), "capture variant");
        auto offset = (401 * 106 + 200) * 4;
        expect(pixels[offset] == 0 && pixels[offset+1] == 255 && pixels[offset+2] == 0, "green");
        front.flags |= SG_ShadowsOnly | SG_CastShadow;
        expect(sg_render(renderer,&frame,&front,1,0) && sg_capture(renderer,pixels.data(),401,212,401*4)
               && !sg_batches(renderer,0) && pixels[offset]==255 && !pixels[offset+1],
               "ShadowsOnly suppresses custom color and depth");
        front.flags = SG_Unlit | mode;
        // PSMain não consulta a orientação. O rasterizador deve alternar
        // a face dentro do mesmo passe mesmo com o mesmo programa.
        std::array pieces{front,front,front,front};
        for (int i = 0; i < 4; ++i) {
            pieces[i].world[0] = i == 3 ? -.22f : .22f;
            pieces[i].world[12] = -.75f + .5f * i;
        }
        pieces[0].flags |= SG_CullFront;
        pieces[1].flags |= SG_CullBack;
        pieces[3].flags |= SG_CullFront;
        expect(sg_render(renderer,&frame,pieces.data(),4,0),"mixed raster modes");
        expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture raster modes");
        for (int i = 0; i < 4; ++i) {
            int p = 4 * (401 * 106 + 50 + 100 * i);
            expect(pixels[p + (i % 2 ? 0 : 1)] == 255 && pixels[p + (i % 2 ? 1 : 0)] == 0,
                   "material front/back/none and negative scale");
        }
    }
    std::puts("D3D12 face culling: depth, outline, shadow, custom opaque/alpha/alpha-write OK");
    SGVolume volume{};
    volume.film[0] = volume.film[1] = volume.film[2] = 1;
    volume.grade[2] = -1;
    volume.glare[3] = 1;
    expect(sg_volume(renderer, &volume), "sg_volume");
    expect(sg_render(renderer, &frame, &front, 1, 0), "grade");
    expect(sg_capture(renderer, pixels.data(), 401, 212, 401*4), "capture grade");
    auto middle = (401*107+200)*4;
    expect(pixels[middle] > 200 && pixels[middle] == pixels[middle+1] &&
           pixels[middle] == pixels[middle+2], "desaturate");
    volume.grade[2] = 0;
    volume.glare[0] = .7f;
    volume.glare[1] = .15f;
    volume.glare[2] = 1.8f;
    expect(sg_volume(renderer, &volume), "enable bloom");
    expect(sg_render(renderer, &frame, &front, 1, 0), "bloom");
    expect(sg_capture(renderer, pixels.data(), 401, 212, 401*4), "capture bloom");
    bool spill = false;
    for(int x=0;x<200;++x){
        auto o=(401*107+x)*4;
        if(pixels[o]>248 && pixels[o+1]>20)spill=true;
    }
    expect(spill,"HDR bloom reaches the background");
    {
        SGVolumeOptics optics{};
        auto renderOptics = [&]() {
            expect(sg_volume_optics(renderer, &optics), "sg_volume_optics");
            expect(sg_render(renderer, &frame, &front, 1, 0), "draw optics");
            expect(sg_capture(renderer, pixels.data(),401,212,401*4), "capture optics");
        };
        auto &settings=optics.grade.base.settings;
        settings=volume;
        const auto legacy=pixels;
        renderOptics();
        expect(pixels==legacy,"neutral optics preserve SGVolume and the original bloom");
        optics.bloomTint[1]=0;
        renderOptics();
        expect(pixels!=legacy && pixels[middle+1]==255, "bloom tint only affects the halo");
        bool reduced=false;
        for(int x=0;x<200;++x){
            auto o=(401*107+x)*4;
            if(legacy[o]>248 && legacy[o+1]>20 && pixels[o+1]==0)reduced=true;
        }
        expect(reduced,"remove green from bloom in linear space");
        settings.glare[0]=0;
        renderOptics();
        const auto identity=pixels;
        const auto left=(401*107+75)*4+1, top=(401*39+200)*4+1;
        expect(identity[left]>245 && identity[top]>245,"probe borders");
        settings.lens[1]=1;
        optics.radial[3]=0;
        renderOptics();
        expect(pixels[left]<5 && pixels[top]>245,"lens X only");
        optics.radial[2]=0;optics.radial[3]=1;
        renderOptics();
        expect(pixels[left]>245 && pixels[top]<5,"lens Y only");
        optics.radial[1]=.2f;
        renderOptics();
        expect(pixels[top]>245,"offset lens center");
        optics.radial[1]=.5f;
        optics.bloomTint[3]=1.3f;
        renderOptics();
        expect(pixels[top]>245 && pixels!=identity,"lens zoom");
        optics.radial[3]=0;
        renderOptics();
        expect(pixels==identity,"axes off deactivate distortion and zoom");
        settings.lens[1]=0;optics.radial[2]=optics.radial[3]=1;
        renderOptics();
        expect(pixels==identity,"idle lens preserves framing");
        auto noiseEnergy=[&]{
            unsigned energy=0;
            for(int y=84;y<116;y++)for(int x=160;x<240;x++)energy+=pixels[(401*y+x)*4];
            return energy;
        };
        settings.lens[3]=1;
        renderOptics();
        const auto noise=noiseEnergy();
        optics.grainSettings[0]=1;
        renderOptics();
        expect(noise>0 && noiseEnergy()<noise*3/4,"grain response attenuates highlights");
        expect(sg_volume_grade(renderer,&optics.grade),"legacy grade after extended grade");
        expect(sg_render(renderer,&frame,&front,1,0),"reset optics");
        expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture reset");
        expect(noiseEnergy()==noise,"legacy grade clears optical parameters");
        settings.lens[3]=0;
        settings.grade[0]=-2;
        optics.grainSettings[1]=1; // bytes reservados de clientes de versões anteriores
        renderOptics();
        const auto ungraded=pixels;
        SGVolumeWheels wheels{};
        wheels.optics=optics;
        auto wheelPixel=[&]() {
            expect(sg_volume_wheels(renderer,&wheels),"sg_volume_wheels");
            expect(sg_render(renderer,&frame,&front,1,0),"draw color wheels");
            expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture color wheels");
            return pixels[middle+1];
        };
        const auto midtone=wheelPixel();
        expect(midtone>100 && midtone<165 && pixels==ungraded,"neutral wheels preserve color");
        wheels.liftGrade[3]=.125f;
        expect(wheelPixel()>midtone+20 && pixels[middle]>85,"lift brightens black");
        wheels.liftGrade[3]=0;
        wheels.gammaGrade[3]=.5f;
        expect(wheelPixel()>midtone+25 && pixels[middle]==0,"gamma brightens midtones only");
        wheels.gammaGrade[3]=0;
        wheels.gainGrade[3]=-.5f;
        expect(wheelPixel()<midtone-25 && pixels[middle]==0,"negative gain dims green");
        wheels.gainGrade[3]=0;
        wheels.liftGrade[0]=1.7f;
        expect(wheelPixel()<midtone && pixels[middle+2]>60 && pixels[middle]==0,"lift isolates red");
        wheels.optics.grainSettings[1]=0;
        expect(wheelPixel()==midtone && pixels==ungraded,"disabled wheels are neutral");
        wheels.optics.grainSettings[1]=1;
        wheelPixel();
        renderOptics();
        expect(pixels==ungraded,"old ABI resets wheels and ignores reserved flag");
        std::puts("LiftGammaGain: linear offset, power, gain, chroma, bypass and ABI OK");
        std::puts("Optics: isolated axes, center, scale, colored bloom, grain response and old ABI OK");
    }
    volume.grade[2]=-1;
    SGDraw hud=back;
    hud.flags=SG_Unlit | SG_Overlay;
    hud.color[1]=hud.color[2]=0;
    expect(sg_volume(renderer,&volume),"desaturate scene");
    expect(sg_render(renderer,&frame,&hud,1,0),"hud");
    expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture HUD");
    expect(pixels[middle]==0 && pixels[middle+1]==0 && pixels[middle+2]==255, "HUD colors");
    expect(sg_volume(renderer,nullptr),"disable volume");
    std::puts("HDR, separable bloom, saturation and HUD OK");
    const char blue[]="float4 PSComposite() : SV_Target { return float4(0,0,1,1); }";
    const float strengths[]={1,0,0,0}, invalidStrength[]={-.1f,1,0,0};
    expect(!sg_screen_program(renderer,0,blue,sizeof(blue)-1),"reject built-in id");
    expect(!sg_screen_program(renderer,33,blue,sizeof(blue)-1),"screen variant limit");
    expect(!sg_screen_passes(renderer,32,strengths),"reject unknown composite");
    expect(sg_screen_program(renderer,32,blue,sizeof(blue)-1),"compile screen graph");
    expect(sg_screen_passes(renderer,32,strengths),"select screen graph");
    expect(!sg_screen_passes(renderer,32,nullptr) && !sg_screen_passes(renderer,32,invalidStrength),"reject invalid weights");
    expect(!sg_screen_program(renderer,32,"bad shader",10),"reject invalid composite");
    expect(sg_render(renderer,&frame,&front,1,0),"preserve valid composite");
    expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture screen");
    expect(pixels[middle]==255 && !pixels[middle+1] && !pixels[middle+2],"blue screen");
    expect(sg_render(renderer,&frame,&hud,1,0),"hud after composite");
    expect(sg_capture(renderer,pixels.data(),401,212,401*4),"capture after screen");
    expect(!pixels[middle] && !pixels[middle+1] && pixels[middle+2]==255,"hud remains red");
    expect(sg_screen_passes(renderer,0,nullptr),"disable screen graph");
    std::puts("Screen programs, compile recovery, weights and HUD OK");
    expect(!sg_surface(renderer, 1, "bad shader", 10), "reject invalid program");
    expect(!sg_reload(renderer, L"build/d3d12/invalid"), "reject broken pipeline");
    expect(sg_render(renderer, &frame, &front, 1, 0), "preserve compiled program");
    expect(sg_reload(renderer, L"shaders/d3d12"), "reload default");
    expect(!sg_render(renderer, &frame, &front, 1, 0), "old material removed");
    expect(!sg_screen_passes(renderer,32,strengths),"old composite removed");
    std::puts("HLSL variants and reload OK");
    const SGLocalLight point={{0,0,.9f,3},{1,0,0,1},{},{0,1,0,0}};
    SGDraw lit=back;
    lit.flags=SG_CastShadow;
    expect(sg_lights(renderer,&point,1) && sg_render(renderer,&frame,&lit,1,0),"shadow before clear");
    expectShadowSources(renderer,-1,-1,0,"point zero before clear");
    expect(sg_clear(renderer), "clear");
    expectShadowSources(renderer,-1,-1,-1,"resource clear drops atlas diagnostics");
    std::puts("Atlas query / initial, invalid and clear OK");
    expect(!sg_render(renderer, &frame, draws, 2, 0), "missing mesh");
    expect(sg_render(renderer, &frame, nullptr, 0, 0), "empty frame");
    sg_destroy(renderer);
}

int main() {
    auto window = CreateWindowW(L"STATIC", L"Somnium D3D12", WS_POPUP, 0, 0, 320, 180, nullptr, nullptr,
                                GetModuleHandle(nullptr), nullptr);
    expect(window, "CreateWindow");
    CreateDirectoryW(L"build/d3d12/invalid", nullptr);
    std::ofstream("build/d3d12/invalid/Scene.hlsl") << "float4 VSMain() { syntax error }";
    expect(!sg_create(window, L"build/d3d12/invalid", 0) && std::wcsstr(sg_error(), L"VSMain"),
           "invalid shader");
    test(window, 0);
    test(window, 1);
    DestroyWindow(window);
    std::puts("D3D12 OK");
}
