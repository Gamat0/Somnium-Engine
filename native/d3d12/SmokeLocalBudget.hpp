// SPDX-License-Identifier: MIT
#pragma once

static void expectShadowSources(void *renderer,int first,int second,int point,const char *step) {
    expect(sg_shadow_source(renderer,0)==first && sg_shadow_source(renderer,1)==second &&
           sg_shadow_source(renderer,2)==point,step);
}

// Três holofotes RGB e duas pontuais GB coincidem sobre a mesma placa.
// O canal que sobra na sombra identifica a fonte que ficou fora do orçamento.
static void testLocalBudget(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212, mid=4*(106*w+200);
    SGDraw draws[]={back,back};
    draws[0].flags=0;
    draws[0].world[14]=.25f;
    draws[1].flags=SG_CastShadow;
    draws[1].world[0]=draws[1].world[5]=.27f;
    draws[1].world[14]=.55f;
    frame.sunPower[3]=0;
    auto source=[](bool spot,int channel) {
        SGLocalLight light{};
        light.positionRange[2]=.9f;
        light.positionRange[3]=3;
        light.colorPower[channel]=1;
        light.colorPower[3]=.16f;
        light.directionCutoff[2]=-1;
        light.directionCutoff[3]=spot ? .7f : 0;
        light.cone[1]=1;
        return light;
    };
    std::array lights{source(true,0),source(false,0),source(true,0),source(true,1),
                      source(true,2),source(false,1),source(false,2)};
    // Estas fontes fortes estão inteiramente fora do frustum e não ocupam vagas.
    for(int i=0;i<2;++i) {
        lights[i].positionRange[0]=20;
        lights[i].colorPower[3]=1000;
    }
    // A luz ilimitada continua ativa atrás da placa, mas a cobertura de
    // 100 unidades do mapa dela não alcança a câmera.
    lights[1].positionRange[0]=200;
    lights[1].positionRange[2]=-1;
    lights[1].positionRange[3]=0;
    lights[1].colorPower[3]=1000000;
    std::vector<uint8_t> image(w*h*4);
    auto sample=[&](int count) {
        expect(sg_lights(renderer,lights.data(),int(lights.size())),"shadow budget lights");
        expect(sg_render(renderer,&frame,draws,count,0),"shadow budget render");
        expect(sg_capture(renderer,image.data(),w,h,w*4),"shadow budget capture");
        return std::array<int,3>{image[mid+2],image[mid+1],image[mid]};
    };
    const auto full=sample(1);
    expectShadowSources(renderer,-1,-1,-1,"no caster means no atlas selection");
    const auto tied=sample(2);
    expectShadowSources(renderer,2,3,5,"tied sources keep original indices after frustum filtering");
    expect(full[0]>65 && full[1]>95 && full[2]>95,"all local sources illuminate without caster");
    expect(tied[0]<=2 && tied[1]<=2 && std::abs(tied[2]-full[2])<=1,
           "stable shadow ties: first two spots and first point");
    // A esfera de alcance chega à câmera em todos os casos. O cone real
    // pode apontar para fora, ser estreito demais ou cobrir apenas a borda.
    auto &outside=lights[0];
    outside.positionRange[0]=1.2f;
    outside.directionCutoff[0]=1;
    outside.directionCutoff[2]=0;
    expect(sample(2)==tied,"outward spot must not evict a visible shadow");
    expectShadowSources(renderer,2,3,5,"outward cone rejected");
    outside.directionCutoff[0]=0;
    outside.directionCutoff[2]=-1;
    outside.directionCutoff[3]=.999f;
    expect(sample(2)==tied,"narrow cone misses the visible area");
    expectShadowSources(renderer,2,3,5,"narrow offscreen cone rejected");
    outside.directionCutoff[3]=.95f;
    sample(2);
    expectShadowSources(renderer,0,2,5,"offscreen spot reaches the edge of the view");
    outside.positionRange[0]=20;
    std::puts("Shadow budget / outward, narrow and partially visible cones OK");
    lights[4].colorPower[3]=lights[6].colorPower[3]=.32f;
    const auto ranked=sample(2);
    expectShadowSources(renderer,4,2,6,"priority uses source indices instead of atlas face numbers");
    expect(ranked[0]<=2 && ranked[2]<=2 && std::abs(ranked[1]-full[1])<=1,
           "bright blue sources displace green independently in each budget");

    // O holofote vermelho mais potente está mais longe do olho. O sol
    // também incide atrás do oclusor e não deve clarear os outros canais.
    lights[2].positionRange[2]=1.9f;
    lights[2].colorPower[3]=.2f;
    lights[6].colorPower[3]=0;
    frame.sunPower[3]=1.2f;
    const auto distant=sample(2);
    expectShadowSources(renderer,4,3,5,"distance and disabled point affect the published result");
    expect(distant[0]>20 && distant[1]<=2 && distant[2]<=2,"distance priority and simultaneous sun");
    lights[3].colorPower[1]=.2f;
    lights[3].colorPower[3]=.32f;
    const auto dim=sample(2);
    expectShadowSources(renderer,4,2,5,"RGB priority updates diagnostics");
    expect(dim[0]<=2 && dim[1]>35 && dim[2]<=2,"linear RGB intensity in shadow priority");
    for(auto &light:lights) light.cone[1]=0;
    sample(2);
    expectShadowSources(renderer,-1,-1,-1,"no local shadow when only the sun casts");
    lights[5].cone[1]=.5f;
    sample(2);
    expectShadowSources(renderer,-1,-1,5,"point without spot remains in slot two");
    lights[2].cone[1]=1;
    sample(2);
    expectShadowSources(renderer,2,-1,5,"one spot and one point leave slot one free");
    expect(sg_render(renderer,&frame,nullptr,0,0),"empty frame with active sources");
    expectShadowSources(renderer,-1,-1,-1,"empty frame resets the three slots");
    std::array<SGLocalLight,256> sparse{};
    sparse.back()=source(true,0);
    expect(sg_lights(renderer,sparse.data(),int(sparse.size())) && sg_render(renderer,&frame,draws,2,0),
           "sparse light list");
    expectShadowSources(renderer,255,-1,-1,"last source in a full light list");
    expect(sg_lights(renderer,nullptr,0),"reset shadow budget lights");
    expectShadowSources(renderer,255,-1,-1,"next sg_lights must not invalidate the last camera");
    expect(sg_render(renderer,&frame,draws,2,0),"camera outside the tiled light path");
    expectShadowSources(renderer,-1,-1,-1,"empty light table resets selection");
    std::puts("Atlas sources / tie 2,3,5 / priority 4,2,6 / disabled / point only / empty / index 255 OK");
    std::printf("Local shadow budget: tie B=%d / priority G=%d / distance R=%d / tint G=%d OK\n",
                tied[2],ranked[1],distant[0],dim[1]);
}
