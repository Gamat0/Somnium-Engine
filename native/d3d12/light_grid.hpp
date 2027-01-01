// SPDX-License-Identifier: MIT
#pragma once
#include "Renderer.h"
#include <algorithm>
#include <array>
#include <bit>
#include <cmath>
#include <cstdint>
#include <vector>

namespace somnium::graphics {
// Uma máscara por bloco da tela. Ao contrário de uma lista com capacidade
// menor por bloco, mantém também o caso das 256 fontes sobrepostas.
struct LightGrid {
    static constexpr uint32_t tile=32, limit=256;
    std::vector<SGLocalLight> sources;
    std::vector<uint32_t> masks;
    std::array<uint32_t,4> dimensions{};
    uint32_t occupied=0;
    size_t lightBytes() const {return sources.size()*sizeof(SGLocalLight);}
    size_t maskBytes() const {return masks.size()*sizeof(uint32_t);}
    void clear(){sources.clear();masks.clear();dimensions={};occupied=0;}

    // Projeta a caixa que contém a esfera. Se a luz cortar o plano do olho,
    // conserva a tela inteira para evitar recortes na transição da câmera.
    static bool bounds(const float *m,const SGLocalLight &l, uint32_t width,uint32_t height,
                       uint32_t &left,uint32_t &right,uint32_t &top,uint32_t &bottom){
        auto p=l.positionRange;
        left=top=0;right=(width-1)/tile;bottom=(height-1)/tile;
        float r=p[3];
        if(r<=0)return true;
        float xmin=1e30f,xmax=-1e30f,ymin=xmin,ymax=xmax;
        bool before=true,beyond=true,front=false,behind=false;
        for(uint32_t i=0;i<8;i++){
            float x=p[0]+((i&1)?r:-r),y=p[1]+((i&2)?r:-r),z=p[2]+((i&4)?r:-r);
            auto dot=[&](int k){return x*m[k]+y*m[4+k]+z*m[8+k]+m[12+k];};
            float w=dot(3),depth=dot(2);
            before&=depth<0;beyond&=depth>w;
            if(w<=1.e-6f){behind=true;continue;}
            front=true;
            float cx=dot(0)/w,cy=dot(1)/w;
            xmin=std::min(xmin,cx);xmax=std::max(xmax,cx);
            ymin=std::min(ymin,cy);ymax=std::max(ymax,cy);
        }
        if(!front||before||beyond)return false;
        if(behind)return true;
        if(xmin>1||xmax<-1||ymin>1||ymax<-1)return false;
        auto cell=[](float x,uint32_t extent,float bias){
            float projected=(x*.5f+.5f)*extent+bias;
            return uint32_t(std::clamp(projected,0.f,float(extent-1)))/tile;
        };
        left=cell(xmin,width,-1);right=cell(xmax,width,1);
        top=cell(-ymax,height,-1);bottom=cell(-ymin,height,1);
        return true;
    }
    void prepare(const float *projection,uint32_t width,uint32_t height){
        const uint32_t cols=(width+tile-1)/tile,rows=(height+tile-1)/tile;
        const uint32_t words=uint32_t((sources.size()+31)/32);
        dimensions={cols,rows,words,tile};
        masks.assign(size_t(cols)*rows*words,0);
        occupied=0;
        for(uint32_t i=0;i<sources.size();i++){
            const auto &light=sources[i];
            if(light.colorPower[3]<=0)continue;
            uint32_t left,right,top,bottom;
            if(!bounds(projection,light,width,height,left,right,top,bottom))continue;
            const uint32_t bit=uint32_t(1)<<(i%32);
            for(auto y=top;y<=bottom;y++){
                size_t first=(size_t(y)*cols+left)*words+i/32;
                for(auto x=left;x<=right;x++,first+=words)masks[first]|=bit;
            }
            occupied+=(right-left+1)*(bottom-top+1);
        }
    }
};
static_assert(sizeof(SGLocalLight)==64);
} // namespace somnium::graphics
