// SPDX-License-Identifier: MIT
#pragma once
#include "frustum.hpp"
#include "light_grid.hpp"

namespace somnium::graphics {

// Mesmo layout de LocalFace em Scene.hlsl. O shader subtrai a posição da
// fonte antes de projetar para manter a precisão longe da origem do mundo.
struct LocalFace {
    float originFar[4], rightScale[4], upA[4], forwardB[4];

    ViewFrustum frustum() const {
        // Matriz equivalente à projeção do VS, apenas para descarte da CPU.
        float m[16]{};
        for (int i=0;i<3;++i) {
            float *r=m+4*i;
            r[0]=rightScale[i]*rightScale[3];
            r[1]=upA[i]*rightScale[3];
            r[2]=-forwardB[i]*upA[3];
            r[3]=forwardB[i];
            for(int j=0;j<4;++j) m[12+j]-=originFar[i]*r[j];
        }
        m[14]+=forwardB[3];
        return ViewFrustum(m);
    }
};
static_assert(sizeof(LocalFace)==64);

struct LocalShadows {
    using Sources=std::array<int,3>;
    static constexpr unsigned tile=512, columns=4, rows=2, capacity=columns*rows;
    static constexpr unsigned width=tile*columns, height=tile*rows;
    static constexpr float unlimitedReach=100;
    std::array<LocalFace,capacity> faces{};
    unsigned count=0;

    Sources prepare(LightGrid &grid, const SGFrame &frame, const ViewFrustum &view, bool enabled) {
        count=0;
        struct Choice { SGLocalLight* light=nullptr; double score=0; };
        Choice first, second, point;
        for(auto &source:grid.sources) {
            source.cone[2]=0; // Nunca reutilizar o índice da câmera anterior.
            if(!enabled || source.cone[1]<=0 || source.colorPower[3]<=0) continue;
            const auto *p=source.positionRange, *c=source.colorPower, *d=source.directionCutoff;
            double strength=double(c[3])*std::max({c[0],c[1],c[2]});
            if(strength<=0 || !reachesCamera(source,view)) continue;
            double divisor=1;
            for(int j=0;j<3;++j) {
                double delta=double(frame.eyeTime[j])-p[j];
                divisor+=delta*delta;
            }
            Choice candidate{&source,strength/divisor};
            // A comparação estrita conserva a ordem da cena em empates.
            if(d[3]<=0) {
                if(candidate.score>point.score) point=candidate;
            } else if(candidate.score>first.score) {
                second=first;
                first=candidate;
            } else if(candidate.score>second.score) second=candidate;
        }
        for(auto *light:{first.light,second.light}) {
            if(!light) continue;
            light->cone[2]=float(count+1);
            const float *d=light->directionCutoff;
            float cot=d[3]/std::sqrt(1.f-d[3]*d[3]);
            addFace(*light,d,cot);
        }
        if(point.light) {
            point.light->cone[2]=float(count+1);
            // Pares +X/-X, +Y/-Y, +Z/-Z, na ordem usada por cubeFace.
            for(int face=0;face<6;++face) {
                float axis[3]{};
                axis[face/2]=face%2 ? -1.f : 1.f;
                addFace(*point.light,axis,1);
            }
        }
        // As faces são compactadas no atlas. Os slots de diagnóstico são
        // fixos e referem-se à lista entregue pela câmera, antes da seleção.
        auto index=[&](const Choice &choice) {
            return choice.light ? int(choice.light-grid.sources.data()) : -1;
        };
        return {index(first),index(second),index(point)};
    }
private:
    // Uma esfera de alcance pode cruzar o quadro mesmo quando todo o cone
    // aponta para fora. Teste a maior projeção possível em cada plano da
    // câmera, incluindo a ponta da luz. Só rejeite com separação garantida.
    static bool reachesCamera(const SGLocalLight &light,const ViewFrustum &view) {
        const auto *p=light.positionRange, *axis=light.directionCutoff;
        const double range=p[3]>0 ? p[3] : unlimitedReach;
        const double cosine=axis[3];
        const bool spot=cosine>0;
        auto dot=[](const float *a,const float *b) {
            return double(a[0])*b[0]+double(a[1])*b[1]+double(a[2])*b[2];
        };
        const double norm=spot ? std::sqrt(dot(axis,axis)) : 1;
        if(spot && (cosine>=1 || !(norm>1e-8))) return false;
        const double sine=spot ? std::sqrt(1-cosine*cosine) : 0;
        for(const auto &plane:view.planes) {
            const double distance=dot(p,plane)+plane[3];
            if(distance>=0) continue;
            const double length2=dot(plane,plane);
            double extent=std::sqrt(length2);
            if(spot) {
                const double along=dot(axis,plane)/norm;
                if(along<cosine*extent) {
                    const double across=std::sqrt(std::max(0.,length2-along*along));
                    extent=std::max(0.,along*cosine+across*sine);
                }
            }
            const double tolerance=8e-6*(std::abs(p[0]*plane[0])+std::abs(p[1]*plane[1])+
                                         std::abs(p[2]*plane[2])+std::abs(plane[3])+range*extent);
            if(distance+range*extent < -tolerance) return false;
        }
        return true;
    }
    static float length(const float *v) {
        return std::hypot(v[0],v[1],v[2]);
    }
    static void cross(const float *a, const float *b, float *out) {
        for(int j=0;j<3;++j) out[j]=a[(j+1)%3]*b[(j+2)%3]-a[(j+2)%3]*b[(j+1)%3];
    }
    void addFace(const SGLocalLight &light, const float *axis, float cot) {
        auto &face=faces[count++];
        float *x=face.rightScale,*y=face.upA,*f=face.forwardB;
        const float norm=length(axis);
        for(int j=0;j<3;++j) {
            face.originFar[j]=light.positionRange[j];
            f[j]=axis[j]/norm;
        }
        float hint[3]{};
        hint[std::abs(f[1])>.99f ? 2 : 1]=1;
        cross(f,hint,x);
        const float widthX=length(x);
        for(int j=0;j<3;++j) x[j]/=widthX;
        cross(x,f,y);
        // Duas colunas de guarda por borda são renderizadas de verdade.
        // O PCF lê a sobreposição das faces na costura do cubo.
        x[3]=cot*float(tile-4)/tile;
        const float farZ=light.positionRange[3]>0 ? light.positionRange[3] : unlimitedReach;
        const float nearZ=std::min(.05f*farZ,std::clamp(farZ/4096.f,.001f,.05f));
        face.originFar[3]=farZ;
        // Profundidade invertida (B/z - A) preserva contato no fundo do
        // frustum D32. Calcule A diretamente para evitar a subtração 1 - 1.
        y[3]=nearZ/(farZ-nearZ);
        f[3]=nearZ*(1+y[3]);
    }
};

} // namespace somnium::graphics
