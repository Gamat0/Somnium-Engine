// SPDX-License-Identifier: MIT
#pragma once

// Câmera e luz olham para -Z. Um oclusor verde fica à frente de uma placa
// iluminada em vermelho. Qualquer escrita indevida de profundidade também
// aparece, pois o oclusor é submetido antes da placa.
static void testShadowModes(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212, mid=4*(106*w+200);
    constexpr uint32_t cast=SG_CastShadow|SG_Unlit, hidden=cast|SG_ShadowsOnly;
    frame.viewProjection[10]=-1;
    frame.sunPower[1]=frame.sunPower[2]=0;
    SGDraw items[]={back,back};
    auto &block=items[0];
    auto &plate=items[1];
    block.color[0]=block.color[2]=0;
    block.world[5]=.26f;
    plate.flags=0;
    plate.surface[0]=1;
    plate.world[14]=.15f;
    auto image=[&](bool include=true) {
        std::vector<uint8_t> result(w*h*4);
        expect(sg_render(renderer,&frame,include?items:&plate,include?2:1,0) &&
               sg_capture(renderer,result.data(),w,h,w*4),"shadow modes capture");
        return result;
    };
    for(int frustum:{0,1}) for(int kind=0;kind<3;++kind) {
        expect(sg_frustum(renderer,frustum),"shadow modes frustum");
        SGLocalLight light={{0,0,.95f,2},{1,0,0,1},{0,0,-1,kind==1?.86f:0.f},{}};
        frame.viewProjection[14]=1;
        frame.sunPower[3]=kind==0 ? 1.5f : 0;
        auto enable=[&](bool on){
            frame.sunDirection[3]=on ? 0.f : 1.f;
            light.cone[1]=on ? 1.f : 0.f;
            expect(sg_lights(renderer,&light,kind?1:0),"shadow modes light");
        };
        enable(false);
        block.world[0]=.26f;
        block.world[14]=.55f;
        block.flags=hidden;
        auto clear=image(false);
        expect(clear[mid+2]>150 && image()==clear && sg_batches(renderer,0)==1 &&
               sg_batches(renderer,1)==0,"ShadowsOnly writes neither camera color nor depth without maps");
        block.flags=hidden|SG_Selected;
        auto outline=image();
        int changed=0;
        for(int i=0;i<w*h*4;i+=4)
            changed+=clear[i]!=outline[i] || clear[i+1]!=outline[i+1] || clear[i+2]!=outline[i+2];
        expect(changed>60 && changed<2000 && outline[mid+2]==clear[mid+2] && !outline[mid+1],
               "ShadowsOnly editor outline without fill");
        block.world[14]=.05f;
        expect(image()==clear,"ShadowsOnly selection obeys scene depth");
        block.world[14]=.55f;
        enable(true);
        block.flags=hidden;
        const auto dark=image();
        expect(dark[mid+2]<2 && !dark[mid+1] && sg_batches(renderer,0)==1 && sg_batches(renderer,1)>0,
               "ShadowsOnly occludes the receiver");
        block.flags=SG_ShadowsOnly|SG_Unlit;
        expect(image()==clear,"ShadowsOnly does not implicitly set CastShadow");
        for(bool mirrored:{false,true}) {
            block.world[0]=mirrored ? -.26f : .26f;
            const uint32_t reject=mirrored ? SG_CullFront : SG_CullBack;
            const uint32_t retain=mirrored ? SG_CullBack : SG_CullFront;
            block.flags=cast|reject;
            expect(image()==clear,"one-sided caster culled");
            block.flags|=SG_TwoSidedShadow;
            expect(image()==dark,"TwoSidedShadow only changes light culling");
            block.flags=cast|retain|SG_TwoSidedShadow;
            expect(image()[mid+1]==255,"TwoSidedShadow preserves camera-facing color");
            block.flags=hidden|retain|SG_TwoSidedShadow;
            expect(image()==dark,"combined projection flags");
        }
        frame.viewProjection[14]=.35f;
        block.flags=hidden;
        expect(image()[mid+2]<2 && sg_culled(renderer)==frustum && sg_batches(renderer,0)==1,
               "offscreen ShadowsOnly with and without compaction");
        std::printf("Shadow modes %s / frustum=%d / RGB red %d->%d / outline=%d OK\n",
                    kind==0?"sun":kind==1?"spot":"point",frustum,clear[mid+2],dark[mid+2],changed);
    }
    expect(sg_lights(renderer,nullptr,0),"reset shadow modes");
}
