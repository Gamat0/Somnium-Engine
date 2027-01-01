// SPDX-License-Identifier: MIT
#pragma once

// A projeção identidade desenha a placa (Z=0,15) à frente do oclusor
// (Z=0,55). Só o holofote em Z=0,95 vê o oclusor na frente da placa.
static void testLocalSpot(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212;
    frame.shadow[3]=frame.sunPower[3]=0;
    SGDraw pair[]={back,back};
    auto &plate=pair[0], &block=pair[1];
    plate.flags=0;
    plate.world[14]=.15f;
    plate.surface[0]=1;
    block.flags=SG_CastShadow;
    block.world[0]=block.world[5]=.1f;
    block.world[14]=.55f;
    SGLocalLight spot={{0,-1.f/h,.95f,2},{1,0,0,1},{0,0,-1,.86f},{.97f,0,0,0}};
    std::vector<uint8_t> pixels(w*h*4);
    auto draw=[&]() {
        expect(sg_lights(renderer,&spot,1),"spot source");
        expect(sg_render(renderer,&frame,pair,2,0),"spot shadow render");
        expect(sg_capture(renderer,pixels.data(),w,h,w*4),"spot shadow readback");
    };
    auto red=[&](int dx) { return int(pixels[4*(106*w+200+dx)+2]); };
    draw();
    const int lit=red(0), edge=red(70), side=red(36);
    expect(lit>140 && edge>40 && edge<lit-20 && red(110)==0,"spot cone with no shadow request");
    spot.cone[1]=1;
    draw();
    const int dark=red(0);
    expect(dark<4 && std::abs(red(36)-side)<=1 && std::abs(red(70)-edge)<=1,
           "spot occludes only the projected footprint without sun");
    // A borda esquerda atravessa o pixel central a ~1/4 de texel por passo.
    // O filtro deve ser contínuo, sem recuar nem trocar de lado em um salto.
    int previous=dark, steps=0, peak=0;
    for (int i=-10; i<=10; ++i) {
        block.world[12]=.065f+i*.00025f;
        draw();
        int current=red(0);
        expect(current+1>=previous,"PCF moving spot edge must be monotonic");
        steps+=current>0 && current<lit;
        peak=std::max(peak,current-previous);
        previous=current;
    }
    std::printf("Spot subpixel motion: %d intermediate samples / max sRGB step %d\n",steps,peak);
    expect(steps>=7 && peak<lit/2 && previous==lit,"spot PCF motion stability");
    block.world[12]=0;
    plate.flags=SG_NoReceive;
    draw();
    expect(std::abs(red(0)-lit)<=1,"spot receiver opt-out");
    plate.flags=SG_CastShadow;
    block.flags=0;
    draw();
    expect(std::abs(red(0)-lit)<=1 && std::abs(red(70)-edge)<=1,"spot self-shadow bias and caster opt-out");
    plate.flags=0;
    block.flags=SG_CastShadow;
    block.world[12]=.09f;
    draw();
    expect(std::abs(red(0)-lit)<=1 && red(36)<4,"spot moving occluder");
    spot.positionRange[0]=.18f;
    draw();
    expect(red(0)<4 && red(36)>140,"spot moving light clears old shadow");

    // A metade direita do mapa tem alfa zero. A sombra precisa usar as
    // mesmas UVs e o mesmo corte de alfa da superfície.
    const uint8_t cutout[]={255,255,255,255,255,255,255,0};
    expect(sg_texture(renderer,60,cutout,2,1,8),"spot cutout texture");
    spot.positionRange[0]=block.world[12]=0;
    block.texture=60;
    block.surface[1]=.5f;
    block.flags|=SG_Point;
    draw();
    const int opaque=red(-12), hole=red(12);
    expect(opaque<4 && hole>140,"spot cutout casts only opaque texels");
    spot.cone[0]=0;
    draw();
    expect(red(70)>edge+15 && red(110)==0,"spot sharp edge vs penumbra");
    spot.positionRange[3]=.7f;
    draw();
    expect(red(12)==0 && red(70)==0,"spot beyond light range");
    expect(sg_lights(renderer,nullptr,0),"clear spot shadow source");
    std::printf("Spot shadow sRGB: off %d on %d penumbra %d cutout %d/%d OK\n",lit,dark,edge,opaque,hole);
}

static void testLocalPrecision(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212, mid=4*(106*w+200)+2;
    frame.shadow[3]=frame.sunPower[3]=0;
    SGDraw pair[]={back,back};
    auto &plate=pair[0], &block=pair[1];
    plate.flags=0;
    plate.world[14]=.15f;
    plate.surface[0]=1;
    block.flags=SG_Unlit|SG_CastShadow;
    block.world[0]=block.world[5]=.35f;
    block.world[14]=.18f;
    SGLocalLight lamp={{0,0,80.15f,100},{1,0,0,16000},{0,0,-1,.99875f},{0,1,0,0}};
    std::vector<uint8_t> pixels(w*h*4);
    auto draw=[&](int count) {
        expect(sg_lights(renderer,&lamp,1) && sg_render(renderer,&frame,pair,count,0) &&
               sg_capture(renderer,pixels.data(),w,h,w*4),"precision render");
        return int(pixels[mid]);
    };
    const int lit=draw(1), contact=draw(2);
    std::printf("Local shadow contact 0.03 at 80 units: lit %d / occluded %d\n",lit,contact);
    expect(lit>120 && contact<=1,"preserve distant local shadow contact");
    lamp.cone[3]=1;
    expect(draw(2)==contact,"preserve distant contact in Hard");
    lamp.cone[3]=0;
    // Uma fonte sem alcance continua iluminando além do fim do mapa.
    // Compensar o inverso do quadrado mantém o sinal incidente constante.
    for (bool spot:{false,true}) {
        lamp.positionRange[3]=0;
        lamp.directionCutoff[3]=spot ? .99875f : 0.f;
        block.world[0]=block.world[5]=3.5f;
        auto distance=[&](float d) {
            lamp.positionRange[2]=d+.15f;
            lamp.colorPower[3]=1.5f*d*d;
            return draw(2);
        };
        int nearSample=distance(89), halfway=distance(95), farSample=distance(101);
        std::printf("Unlimited %s sRGB at 89/95/101: %d %d %d\n",
                    spot?"spot":"point",nearSample,halfway,farSample);
        expect(nearSample<=1 && halfway>120 && halfway<140 && farSample>170 &&
               farSample<190,"unlimited light shadow fades without clipping illumination");
    }
    lamp.positionRange[3]=110;
    for (uint32_t mode:{SG_NoReceive,SG_DebugAlbedo,SG_DebugMetal,SG_Wireframe}) {
        plate.flags=mode;
        draw(2);
        expect(sg_batches(renderer,1)==0,"skip atlas without active receiver");
    }
    // Uma placa vista em ângulo oblíquo não pode criar padrões sobre si
    // mesma ao atravessar frações de texel da fonte.
    int error=0;
    for (int hard:{0,1}) for (int i=0;i<5;++i) {
        lamp={{.9f+i*.001f,.4f,.60f,4},{1,0,0,2},{-.9f,-.4f,-.45f,.38f},{0,1,0,float(hard)}};
        plate.flags=0;
        draw(1);
        auto reference=pixels;
        plate.flags=SG_CastShadow;
        draw(1);
        for(int y=55;y<155;++y) for(int x=95;x<305;++x) {
            int red=4*(y*w+x)+2;
            error=std::max(error,std::abs(int(pixels[red])-reference[red]));
        }
    }
    std::printf("Oblique local Soft + Hard / max self-shadow delta %d\n",error);
    expect(error<=2,"stable oblique receiver-plane bias");
    expect(sg_lights(renderer,nullptr,0),"reset precision source");
}

static void testLocalBatch(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401,h=212,mid=4*(106*w+200)+2;
    frame.shadow[3]=frame.sunPower[3]=0;
    SGDraw scene[]={back,back,back,back};
    scene[0].flags=0;
    scene[0].world[14]=.15f;
    for(int i=1;i<=3;++i) {
        auto &block=scene[i];
        block.flags=SG_CastShadow;
        block.world[0]=block.world[5]=.045f;
        block.world[12]=.09f*(i-2);
        block.world[14]=.55f;
        block.surface[0]=.2f*i;
        block.emissionMetal[3]=.25f*i;
    }
    SGLocalLight lamp={{0,0,.95f,2},{1,0,0,1},{0,0,-1,.86f},{0,1,0,0}};
    expect(sg_lights(renderer,&lamp,1),"batch source");
    auto draw=[&](bool instancing,int batches) {
        std::vector<uint8_t> image(w*h*4);
        expect(sg_instancing(renderer,instancing) && sg_render(renderer,&frame,scene,4,0) &&
               sg_capture(renderer,image.data(),w,h,w*4),"shadow batch render");
        expect(sg_batches(renderer,0)==4 && sg_batches(renderer,1)==batches,"local shadow batches");
        return image;
    };
    auto reference=draw(false,3);
    expect(reference[mid]==0 && draw(true,1)==reference,"merge local shadow materials without pixel changes");
    scene[2].color[3]=.5f;
    scene[2].surface[1]=.75f;
    expect(draw(true,3)[mid]>140,"preserve per-material alpha cutoff when batching");
    expect(sg_lights(renderer,nullptr,0),"reset shadow batch");
    std::puts("Local batch: 3 to 1 / pixel identity / separate alpha cutoff OK");
}

static void testShadowStrength(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212, mid=4*(106*w+200);
    SGDraw pair[]={back,back};
    pair[0].flags=0;
    pair[0].surface[0]=1;
    pair[0].world[14]=.15f;
    pair[1].flags=SG_Unlit|SG_CastShadow;
    pair[1].world[0]=pair[1].world[5]=.3f;
    pair[1].world[14]=.55f;
    frame.skyPower[2]=frame.ground[2]=.78539816f;
    frame.skyPower[3]=1;
    frame.sunPower[1]=frame.sunPower[2]=0;
    std::vector<uint8_t> pixels(w*h*4);
    auto linear=[](int c){return std::pow((c/255.f+.055f)/1.055f,2.4f);};
    for(int hard:{0,1}) for(int kind=0;kind<3;++kind) {
        SGLocalLight source={{0,0,.95f,2},{1,0,0,1},{0,0,-1,kind==1?.86f:0.f},{}};
        source.cone[3]=float(hard);
        frame.sunPower[3]=kind==0 ? 1.5f : 0;
        int red[3]{};
        for(int i=0;i<3;++i) {
            source.cone[1]=i*.5f;
            frame.sunDirection[3]=2*hard+1-source.cone[1];
            expect(sg_lights(renderer,&source,kind==0 ? 0 : 1) && sg_render(renderer,&frame,pair,2,0) &&
                   sg_capture(renderer,pixels.data(),w,h,w*4),"shadow strength capture");
            red[i]=pixels[mid+2];
            expect(std::abs(pixels[mid]-137)<=1,"shadow strength leaves blue ambient unchanged");
            expect((sg_batches(renderer,1)>0)==(i>0),"strength zero skips shadow passes");
        }
        float half=linear(red[1])/linear(red[0]);
        std::printf("Shadow strength %s %s, sRGB 0/0.5/1: %d %d %d | linear ratio %.4f\n",
                    kind==0?"sun":kind==1?"spot":"point",hard?"Hard":"Soft",red[0],red[1],red[2],half);
        expect(red[0]>150 && red[2]<=1 && std::abs(half-.5f)<.012f,"half-strength linear shadow");
    }
    expect(sg_lights(renderer,nullptr,0),"reset shadow strength lights");
}

static void testShadowFilter(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401,h=212,mid=4*(106*w+200)+2;
    SGDraw objects[]={back,back};
    objects[0].flags=0;
    objects[0].surface[0]=1;
    objects[0].world[14]=.15f;
    objects[1].flags=SG_CastShadow|SG_ShadowsOnly;
    objects[1].world[0]=objects[1].world[5]=.1f;
    objects[1].world[14]=.55f;
    // Ampliar a borda para que cada texel do mapa cubra mais de um pixel.
    frame.viewProjection[0]=4;
    std::array<std::array<std::array<uint8_t,w>,2>,3> profiles{};
    for(int kind=0;kind<3;++kind) {
        SGLocalLight source={{0,0,.95f,2},{1,0,0,1},{0,0,-1,kind==1?.86f:0.f},{}};
        frame.sunPower[3]=kind==0 ? 1.5f : 0;
        auto capture=[&](bool hard,bool enabled) {
            source.cone[1]=enabled ? 1.f : 0.f;
            source.cone[3]=hard ? 1.f : 0.f;
            frame.sunDirection[3]=(hard?2.f:0.f)+(enabled?0.f:1.f);
            std::vector<uint8_t> pixels(w*h*4);
            expect(sg_lights(renderer,&source,kind==0 ? 0 : 1) && sg_render(renderer,&frame,objects,2,0) &&
                   sg_capture(renderer,pixels.data(),w,h,w*4),"shadow filter capture");
            return pixels;
        };
        const auto clear=capture(false,false), soft=capture(false,true), hard=capture(true,true);
        expect(capture(true,false)==clear && capture(false,true)==soft,"filter toggle and reset");
        for(int x=0;x<w;++x) {
            int p=4*(106*w+x)+2;
            profiles[kind][0][x]=soft[p];
            profiles[kind][1][x]=hard[p];
        }
        int softEdge=0, hardEdge=0;
        for(int x=-160;x<=160;++x) {
            int p=mid+4*x;
            softEdge+=soft[p]>1 && soft[p]+1<clear[p];
            hardEdge+=hard[p]>1 && hard[p]+1<clear[p];
        }
        std::printf("Filter %s / intermediate pixels across two edges: Soft=%d Hard=%d\n",
                    kind==0?"sun":kind==1?"spot":"point",softEdge,hardEdge);
        expect(clear[mid]>140 && !soft[mid] && !hard[mid] && hard[mid+4*150]==clear[mid+4*150] &&
               softEdge>=4 && hardEdge==0,"hard single depth vs soft PCF edges");
    }
    // Sol vermelho, holofote verde e pontual azul. Compare cada canal do
    // mesmo quadro ao perfil isolado, alternando o filtro de cada fonte.
    frame.sunPower[1]=frame.sunPower[2]=0;
    frame.sunPower[3]=1.5f;
    SGLocalLight lights[]={
        {{0,0,.95f,2},{0,1,0,1},{0,0,-1,.86f},{0,1,0,0}},
        {{0,0,.95f,2},{0,0,1,1},{},{0,1,0,0}}
    };
    int error=0;
    for(int mask:{1,2,4}) {
        frame.sunDirection[3]=mask&1 ? 2.f : 0.f;
        lights[0].cone[3]=mask&2 ? 1.f : 0.f;
        lights[1].cone[3]=mask&4 ? 1.f : 0.f;
        std::vector<uint8_t> pixels(w*h*4);
        expect(sg_lights(renderer,lights,2) && sg_render(renderer,&frame,objects,2,0) &&
               sg_capture(renderer,pixels.data(),w,h,w*4),"mixed shadow filters");
        for(int x=0;x<w;++x) for(int k=0;k<3;++k)
            error=std::max(error,std::abs(int(pixels[4*(106*w+x)+2-k])-profiles[k][(mask>>k)&1][x]));
    }
    std::printf("Mixed filters sun R / spot G / point B / maximum error %d\n",error);
    expect(error<=1,"mixed Hard/Soft per-light independence");
    expect(sg_lights(renderer,nullptr,0),"reset shadow filters");
}
