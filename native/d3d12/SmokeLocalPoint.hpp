// SPDX-License-Identifier: MIT
#pragma once

static void testLocalPoint(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212;
    frame.shadow[3]=frame.sunPower[3]=frame.backgroundFog[2]=0;
    frame.viewProjection[14]=.75f;
    back.flags=0;
    back.world[14]=0;
    auto red=[](int x,int y){ return (y*w+x)*4+2; };
    expect(sg_frustum(renderer,1),"point shadow frustum");
    // A luz fica em U+N e o oclusor no meio do caminho, em Z de clipe
    // 1,25. A costura passa pela coluna 200. Três rotações cobrem os
    // pares de faces (-X,+Z), (-Y,+X) e (-Z,+Y) do cubo da fonte.
    for(int u=0;u<3;++u) {
        int v=(u+1)%3, n=(u+2)%3;
        for(int i=0;i<3;++i) {
            frame.eyeTime[i]=i==n ? -1.f : 0.f;
            for(int j=0;j<3;++j)
                frame.viewProjection[4*j+i]=back.world[4*i+j]=0;
        }
        frame.viewProjection[4*u]=back.world[u]=1;
        frame.viewProjection[4*v+1]=back.world[4+v]=-1;
        frame.viewProjection[4*n+2]=back.world[8+n]=-1;
        SGDraw pair[]={back,back};
        pair[1].flags=SG_CastShadow;
        pair[1].world[u]=.18f;
        pair[1].world[4+v]=-.18f;
        pair[1].world[12+u]=.5f;
        pair[1].world[12+n]=-.5f;
        SGLocalLight lamp{};
        lamp.positionRange[u]=1;
        lamp.positionRange[n]=-1;
        lamp.positionRange[3]=4;
        lamp.colorPower[0]=1;
        lamp.colorPower[3]=3;
        auto capture=[&](int count,bool shadows) {
            lamp.cone[1]=shadows ? 1.f : 0.f;
            expect(sg_lights(renderer,&lamp,1) && sg_render(renderer,&frame,pair,count,0),"point shadow draw");
            std::vector<uint8_t> pixels(w*h*4);
            expect(sg_capture(renderer,pixels.data(),w,h,w*4),"point shadow readback");
            return pixels;
        };
        const auto clear=capture(1,false);
        const auto shadow=capture(2,true);
        expect(sg_culled(renderer)==1 && sg_batches(renderer,0)==1,"point shadow off-camera caster");
        int peak=0;
        for(int y=94;y<=118;y+=6) for(int x=180;x<=220;++x) {
            expect(clear[red(x,y)]>80,"point seam reference lit");
            peak=std::max(peak,int(shadow[red(x,y)]));
        }
        std::printf("Point shadow seam %d: lit %d / peak blocked %d\n",u,clear[red(200,106)],peak);
        expect(peak<=3,"point shadow continuous across cube faces");
        for(int x:{110,290})
            expect(clear[red(x,106)]>50 && std::abs(shadow[red(x,106)]-clear[red(x,106)])<=1,
                   "point shadow preserves uncovered pixels");
        expect(capture(2,false)==clear,"disabled point shadow restores every pixel");
    }
    expect(sg_lights(renderer,nullptr,0),"reset point shadows");
}
