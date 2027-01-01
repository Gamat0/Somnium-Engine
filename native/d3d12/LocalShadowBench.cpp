// SPDX-License-Identifier: MIT
// Executável de medição isolado. Execute ao lado da DLL e de shaders/d3d12.
#include "Renderer.h"
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdio>
#include <vector>

static void require(bool valid, const char *operation) {
    if (!valid) throw operation;
}

static void measure(void *renderer, bool baseline) {
    constexpr int width=640, height=360, warmup=20, samples=81;
    require(sg_resize(renderer,width,height),"resize");
    // Projeção ortográfica de cima. O tampo de cada coluna fica entre
    // as fontes e o chão. As faces laterais também projetam sombra.
    SGFrame frame{};
    frame.viewProjection[0]=.25f;
    frame.viewProjection[5]=1.f/2.25f;
    frame.viewProjection[10]=-1.f/6;
    frame.viewProjection[14]=5.f/6;
    frame.viewProjection[15]=1;
    frame.eyeTime[2]=5;
    SGVertex vertices[24]{};
    uint32_t indices[36]{};
    for (int face=0;face<6;face++) {
        const int axis=face/2;
        for (int i=0;i<4;i++) {
            auto &v=vertices[4*face+i];
            v.position[axis]=v.normal[axis]=(face&1)?1.f:-1.f;
            v.position[(axis+1)%3]=(i==1||i==2)?v.normal[axis]:-v.normal[axis];
            v.position[(axis+2)%3]=(i>=2)?1.f:-1.f;
            for (float &c:v.color) c=1;
        }
        int k=face*6;
        for (int j:{0,1,2,0,2,3}) indices[k++]=4*face+j;
    }
    require(sg_mesh(renderer,1,vertices,24,indices,36),"box mesh");
    SGDraw box{};
    box.mesh=1;
    box.world[0]=4; box.world[5]=2.25f;
    box.world[10]=.05f; box.world[14]=-.05f; box.world[15]=1;
    box.color[0]=box.color[1]=box.color[2]=.8f; box.color[3]=1;
    box.surface[0]=.8f;
    std::vector<SGDraw> scene{box};
    box.flags=SG_CastShadow;
    box.world[0]=.15f; box.world[5]=.13f;
    for (int y=-2;y<=2;y++) for (int x=-4;x<=4;x++) {
        box.world[12]=.86f*x;
        box.world[13]=.79f*y;
        box.world[10]=box.world[14]=.17f+.035f*((x+2*y+8)%5);
        scene.push_back(box);
    }
    // Cada fonte tem seu próprio canal para verificar a oclusão individual.
    SGLocalLight lights[]={
        {{-2,.5f,2.2f,6},{1,0,0,9},{0,0,-1,.56f},{.74f,0,0,0}},
        {{2,-.5f,2.1f,6},{0,1,0,9},{0,0,-1,.56f},{.74f,0,0,0}},
        {{0,0,1.7f,6},{0,0,1,6},{},{}}
    };
    std::vector<uint8_t> image(width*height*4), reference;
    std::printf("%ls | %dx%d | %zu draws | warmup=%d samples=%d per mode\n",
                sg_adapter(renderer),width,height,scene.size(),warmup,samples);
    struct Scenario { int enabled; bool hard; };
    for (auto [enabled, hard]:std::array{Scenario{0,false},Scenario{1,false},Scenario{3,false},Scenario{3,true}}) {
        if (baseline && enabled) break; // Também roda com DLLs sem sombras locais.
        for (int i=0;i<3;i++) {
            lights[i].cone[1]=i<enabled?1.f:0.f;
            lights[i].cone[3]=hard?1.f:0.f;
        }
        require(sg_lights(renderer,lights,3),"lights");
        std::array<double,samples> times{};
        // Os timestamps são lidos com atraso. O aquecimento descarta também
        // as leituras do modo anterior. A captura fica fora da amostragem.
        for (int n=-warmup;n<samples;n++) {
            require(sg_render(renderer,&frame,scene.data(),int(scene.size()),0),"render");
            if (n<0) continue;
            times[n]=sg_gpu_milliseconds(renderer);
            require(std::isfinite(times[n]) && times[n]>0,"GPU timestamps unavailable");
        }
        std::sort(times.begin(),times.end());
        require(sg_capture(renderer,image.data(),width,height,width*4),"capture");
        if (!enabled) reference=image;
        int darkened[3]{};
        for (size_t i=0;i<image.size();i+=4)
            for (int c=0;c<3;c++)
                darkened[c]+=int(reference[i+2-c])-image[i+2-c]>=8;
        std::printf("shadows=%d filter=%s GPU median=%.4f ms p95=%.4f ms color_batches=%d shadow_batches=%d "
                    "darkened_RGB=%d,%d,%d\n",enabled,hard?"Hard":"Soft",times[samples/2],times[(95*samples+99)/100-1],
                    sg_batches(renderer,0),sg_batches(renderer,1),darkened[0],darkened[1],darkened[2]);
        for (int c=0;c<3;c++)
            require(c<enabled?darkened[c]>128:darkened[c]==0,"unexpected shadow footprint");
    }
}

int main(int argc, char **argv) {
    HWND window=CreateWindowW(L"STATIC",L"Somnium D3D12",WS_POPUP,0,0,640,360,
                              nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    if (!window) return 1;
    auto *renderer=sg_create(window,L"shaders/d3d12",0);
    int result=0;
    try {
        require(renderer!=nullptr,"sg_create");
        measure(renderer,argc>1 && lstrcmpA(argv[1],"--baseline")==0);
    } catch (const char *step) {
        std::fprintf(stderr,"%s: %ls\n",step,sg_error());
        result=1;
    }
    if (renderer) sg_destroy(renderer);
    DestroyWindow(window);
    return result;
}
