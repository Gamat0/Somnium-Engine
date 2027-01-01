// SPDX-License-Identifier: MIT
#pragma once
#include "Renderer.h"
#include <algorithm>
#include <cmath>

namespace somnium::graphics {

struct LocalBox {
    float center[3]{}, half[3]{};
    bool valid = false;
    void update(const SGVertex* vertices, int count) noexcept {
        valid = false;
        if (!vertices || count < 1) return;
        float low[3], high[3];
        for (int j=0;j<3;++j) low[j]=high[j]=vertices[0].position[j];
        for (int i=0;i<count;++i) {
            for (int j=0;j<3;++j) {
                const float x=vertices[i].position[j];
                if (!std::isfinite(x)) return;
                low[j]=std::min(low[j],x);
                high[j]=std::max(high[j],x);
            }
        }
        for (int j=0;j<3;++j) {
            center[j]=low[j]*.5f+high[j]*.5f;
            half[j]=high[j]*.5f-low[j]*.5f;
        }
        valid = true;
    }
};

// Teste conservador. Os planos são as colunas de viewProjection combinadas
// para -w <= x,y <= w e 0 <= z <= w. A caixa mundial contém a peça mesmo
// com rotação, escala negativa ou cisalhamento de uma cadeia de pais.
struct ViewFrustum {
    float planes[6][4];
    float magnitude[4];
    explicit ViewFrustum(const float* vp) noexcept {
        for (int i=0;i<4;++i) {
            const auto* row=vp+i*4;
            planes[0][i]=row[3]+row[0];
            planes[1][i]=row[3]-row[0];
            planes[2][i]=row[3]+row[1];
            planes[3][i]=row[3]-row[1];
            planes[4][i]=row[2];
            planes[5][i]=row[3]-row[2];
            magnitude[i]=std::abs(row[3])+std::max({std::abs(row[0]),std::abs(row[1]),std::abs(row[2])});
        }
    }
    bool outside(const LocalBox& box, const SGDraw& item) const noexcept {
        if (!box.valid || (item.flags & (SG_Overlay|SG_Backdrop|SG_Particles))) return false;
        float center[3], half[3];
        float tolerance=magnitude[3]+1.f;
        for (int j=0;j<3;++j) {
            const float* column=item.world+j;
            const float a=column[0],b=column[4],c=column[8],d=column[12];
            center[j]=a*box.center[0]+b*box.center[1]+c*box.center[2]+d;
            half[j]=std::abs(a)*box.half[0]+std::abs(b)*box.half[1]+std::abs(c)*box.half[2];
            // Inclua a magnitude antes de cancelamentos em coordenadas grandes.
            tolerance+=magnitude[j]*(half[j]+std::abs(a*box.center[0])+std::abs(b*box.center[1])+
                                     std::abs(c*box.center[2])+std::abs(d));
        }
        tolerance*=.000008f;
        for(const auto& plane:planes) {
            float support=plane[3];
            for(int i=0;i<3;++i) support+=plane[i]*center[i]+std::abs(plane[i])*half[i];
            if (support < -tolerance) return true;
        }
        return false;
    }
};
} // namespace somnium::graphics
