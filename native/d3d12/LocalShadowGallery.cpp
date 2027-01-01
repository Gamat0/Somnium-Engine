// SPDX-License-Identifier: MIT
// Sonda independente. Execute junto à DLL e a shaders/d3d12/Scene.hlsl.
// Cada saída é um quadro BGRA8 sRGB de 960 x 540, sem cabeçalho.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include "Renderer.h"
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <fstream>
#include <vector>

namespace {
constexpr int width=960, height=540;
constexpr float pi=3.14159265359f;
struct V {
    float x,y,z;
    V operator+(V b) const { return {x+b.x,y+b.y,z+b.z}; }
    V operator-(V b) const { return {x-b.x,y-b.y,z-b.z}; }
    V operator*(float k) const { return {x*k,y*k,z*k}; }
};
float dot(V a,V b) { return a.x*b.x+a.y*b.y+a.z*b.z; }
V cross(V a,V b) { return {a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x}; }
V unit(V a) { return a*(1.f/std::sqrt(dot(a,a))); }

struct Mesh {
    std::vector<SGVertex> vertices;
    std::vector<uint32_t> indices;
    void vertex(V p,V n,float shade=1) {
        vertices.push_back({{p.x,p.y,p.z},{n.x,n.y,n.z},{0,0},{shade,shade,shade,1}});
    }
    void face(V a,V b,V c,V d,float shade) {
        auto i=uint32_t(vertices.size());
        V n=unit(cross(b-a,c-a));
        for (V p:{a,b,c,d}) vertex(p,n,shade);
        indices.insert(indices.end(),{i,i+1,i+2,i,i+2,i+3});
    }
    void extrude(V a,V b,V c,V d,float shade=1) {
        V z{0,0,1};
        face(a,b,c,d,shade);
        face(d-z,c-z,b-z,a-z,shade);
        face(a-z,b-z,b,a,shade);
        face(b-z,c-z,c,b,shade);
        face(c-z,d-z,d,c,shade);
        face(d-z,a-z,a,d,shade);
    }
    bool send(void* renderer,int id) const {
        return sg_mesh(renderer,id,vertices.data(),int(vertices.size()),indices.data(),int(indices.size()));
    }
};

Mesh arch(float inner,float outer,int blocks,float joint) {
    Mesh mesh;
    auto point=[](float r,float angle) { return V{r*std::cos(angle),r*std::sin(angle),.5f}; };
    for (int i=0;i<blocks;i++) {
        float a=pi*i/blocks+joint,b=pi*(i+1)/blocks-joint;
        mesh.extrude(point(inner,a),point(outer,a),point(outer,b),point(inner,b),
                     joint ? .87f+.035f*((i*7)%5) : 1.f);
    }
    return mesh;
}

Mesh sphere() {
    Mesh mesh;
    constexpr uint32_t segments=64, rings=32, stride=segments+1;
    for (uint32_t j=0;j<=rings;j++) for (uint32_t i=0;i<=segments;i++) {
        float u=2*pi*i/segments,v=pi*j/rings;
        V n{std::sin(v)*std::cos(u),std::cos(v),std::sin(v)*std::sin(u)};
        mesh.vertex(n,n);
        if (i && j) {
            uint32_t k=j*stride+i;
            mesh.indices.insert(mesh.indices.end(),{k-stride-1,k-stride,k,k,k-1,k-stride-1});
        }
    }
    return mesh;
}

SGFrame viewpoint() {
    SGFrame frame{};
    V eye{6.6f,6.2f,10.5f}, target{0,1.45f,.3f};
    V forward=unit(target-eye), right=unit(cross(forward,{0,1,0})), up=cross(right,forward);
    float sy=1.f/std::tan(18.f*pi/180), sx=sy*height/width;
    constexpr float nearZ=.1f,farZ=55,scale=farZ/(farZ-nearZ);
    float m[]={
        sx*right.x,sy*up.x,scale*forward.x,forward.x,
        sx*right.y,sy*up.y,scale*forward.y,forward.y,
        sx*right.z,sy*up.z,scale*forward.z,forward.z,
        -sx*dot(right,eye),-sy*dot(up,eye),-scale*(dot(forward,eye)+nearZ),-dot(forward,eye)};
    std::copy_n(m,16,frame.viewProjection);
    frame.eyeTime[0]=eye.x; frame.eyeTime[1]=eye.y; frame.eyeTime[2]=eye.z;
    frame.skyPower[0]=.13f; frame.skyPower[1]=.18f; frame.skyPower[2]=.28f; frame.skyPower[3]=1;
    frame.ground[0]=.09f; frame.ground[1]=.064f; frame.ground[2]=.055f;
    return frame;
}

// Pátio com arco de aduelas, faixa incrustada e duas esculturas sobre pedestais.
std::vector<SGDraw> courtyard() {
    std::vector<SGDraw> draws;
    auto put=[&](int id,V p,V size,V color,float rough=.66f,float metal=0.f) {
        SGDraw item{};
        item.mesh=id; item.flags=SG_CastShadow;
        item.world[0]=size.x; item.world[5]=size.y; item.world[10]=size.z; item.world[15]=1;
        item.world[12]=p.x; item.world[13]=p.y; item.world[14]=p.z;
        item.color[0]=color.x; item.color[1]=color.y; item.color[2]=color.z; item.color[3]=1;
        item.surface[0]=rough; item.emissionMetal[3]=metal;
        item.uvTransform[0]=item.uvTransform[1]=1;
        draws.push_back(item);
    };
    const V ivory{.78f,.67f,.49f}, slate{.053f,.092f,.13f}, gold{.83f,.45f,.12f};
    put(1,{0,-.16f,1},{28,.25f,22},slate);
    for(int z=-4;z<=6;z++) for(int x=-8;x<=8;x++)
        put(1,{x*1.45f,-.03f,z*1.45f},{1.438f,.06f,1.438f},
            V{.44f,.46f,.48f}*(.90f+.025f*(((x+8)*3+(z+4)*7)%6)),.58f);
    put(1,{0,4,-5.5f},{28,8,.4f},slate);
    put(1,{-7,4,1},{.4f,8,16},slate);
    for(int x=-6;x<=12;x+=2) {
        put(1,{float(x),3,-5.17f},{1.86f,6,.22f},{.13f,.20f,.26f});
        put(1,{float(x),.26f,-5.f},{1.92f,.52f,.26f},slate);
        put(1,{float(x),.55f,-5.f},{1.92f,.06f,.25f},gold,.35f,.5f);
    }
    constexpr float center=-.8f, spring=2.56f;
    for(float x:{center-1.52f,center+1.52f}) {
        put(1,{x,.09f,0},{.99f,.18f,1.12f},slate);
        put(1,{x,.24f,0},{.85f,.12f,.94f},ivory);
        put(1,{x,.34f,0},{.70f,.08f,.84f},gold,.37f,.55f);
        put(1,{x,1.34f,0},{.48f,1.92f,.66f},ivory);
        put(1,{x,1.34f,.335f},{.052f,1.92f,.018f},gold,.37f,.55f);
        put(1,{x,2.335f,0},{.58f,.07f,.72f},gold,.37f,.55f);
        put(1,{x,2.465f,0},{.73f,.19f,.91f},ivory);
    }
    put(2,{center,spring,0},{1,1,.66f},ivory);
    // A argamassa recuada mantém a junta aparente e fecha o vão entre aduelas.
    put(5,{center,spring,0},{1,1,.60f},slate);
    put(3,{center,spring,.339f},{1,1,.02f},gold,.37f,.55f);
    for(int i=0;i<4;i++)
        put(1,{-4.1f,.11f*(i+1),-.84f*i},{2.15f,.22f*(i+1),.83f},ivory*.7f);
    auto plinth=[&](float x,float z,float h,float radius,V tint,float metal) {
        put(1,{x,.08f,z},{1.23f,.16f,1.23f},ivory);
        put(1,{x,h*.5f+.16f,z},{1.05f,h,1.05f},slate);
        put(1,{x,h+.19f,z},{1.10f,.06f,1.10f},gold,.37f,.55f);
        put(1,{x,h+.28f,z},{1.22f,.12f,1.22f},ivory);
        put(4,{x,h+.34f+radius,z},{radius,radius,radius},tint,.31f,metal);
    };
    plinth(2.55f,-1.18f,1.58f,.68f,{.85f,.24f,.068f},.34f);
    plinth(-3.55f,2.15f,.69f,.49f,{.03f,.52f,.56f},.23f);
    return draws;
}

bool gallery(void* renderer) {
    Mesh cube;
    cube.extrude({-.5f,-.5f,.5f},{.5f,-.5f,.5f},{.5f,.5f,.5f},{-.5f,.5f,.5f});
    if(!sg_resize(renderer,width,height) || !cube.send(renderer,1) ||
       !arch(1.28f,1.76f,27,.0025f).send(renderer,2) || !arch(1.49f,1.55f,54,0).send(renderer,3) ||
       !sphere().send(renderer,4) || !arch(1.30f,1.74f,27,0).send(renderer,5)) return false;
    const auto scene=courtyard();
    const auto frame=viewpoint();
    SGVolume volume{};
    volume.film[0]=volume.film[1]=volume.film[2]=1;
    volume.film[3]=.75f; volume.glare[3]=2;
    if(!sg_volume(renderer,&volume)) return false;
    std::vector<uint8_t> image(width*height*4);
    auto capture=[&](const char* file,float shadows,V origin,float hard=0) {
        V dir=unit(V{-.25f,0,.75f}-origin);
        SGLocalLight lamps[]={
            {{origin.x,origin.y,origin.z,17},{1,.56f,.24f,265},
             {dir.x,dir.y,dir.z,std::cos(43*pi/180)},{std::cos(26*pi/180),shadows,0,hard}},
            {{4.35f,3.7f,2.75f,12},{.14f,.53f,1,76},{},{0,shadows,0,hard}}
        };
        if(!sg_lights(renderer,lamps,2) || !sg_render(renderer,&frame,scene.data(),int(scene.size()),0) ||
           !sg_capture(renderer,image.data(),width,height,width*4)) return false;
        std::ofstream out(file,std::ios::binary);
        out.write(reinterpret_cast<const char*>(image.data()),std::streamsize(image.size()));
        out.close();
        std::printf("%s | %d shadow batches\n",file,sg_batches(renderer,1));
        return bool(out);
    };
    const V initial{-3.f,7.8f,-2.8f};
    return capture("sem.bgra",0,initial) && capture("meia.bgra",.5f,initial) &&
           capture("com.bgra",1,initial) && capture("rigida.bgra",1,initial,1) &&
           capture("movida.bgra",1,{2.3f,7.8f,-2.8f});
}
} // namespace

int main(int argc,char** argv) {
    HWND window=CreateWindowW(L"STATIC",L"Somnium",WS_POPUP,0,0,width,height,nullptr,nullptr,GetModuleHandle(nullptr),nullptr);
    if(!window) return 1;
    auto* renderer=sg_create(window,L"shaders/d3d12",argc>1 && lstrcmpA(argv[1],"--warp")==0);
    if(renderer) std::printf("D3D12 %ls\n",sg_adapter(renderer));
    bool ok=renderer && gallery(renderer);
    if(!ok) std::fprintf(stderr,"Falha na galeria: %ls\n",sg_error());
    if(renderer) sg_destroy(renderer);
    DestroyWindow(window);
    return ok?0:1;
}
