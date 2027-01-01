// SPDX-License-Identifier: MIT
#pragma once

static void testShadowCameras(void *renderer, SGFrame frame, SGDraw back) {
    constexpr int w=401, h=212, left=110, right=290;
    frame.shadow[3]=frame.sunPower[3]=0;
    back.flags=0;
    back.world[0]=.55f;
    back.world[14]=.15f;
    SGDraw pair[]={back,back};
    pair[1].flags=SG_CastShadow;
    pair[1].world[0]=pair[1].world[5]=.075f;
    pair[1].world[14]=.55f;
    SGLocalLight spot={{0,0,.95f,2},{1,0,0,1},{0,0,-1,.8f},{0,1,0,0}};
    std::vector<uint8_t> pixels(w*h*4);
    auto pixel=[&](int x,int channel){return pixels[4*(106*w+x)+channel];};

    // A mesma projeção de luz usa o mesmo espaço no atlas. Cada câmera
    // desloca a placa na tela e muda a posição da sombra sobre ela.
    frame.viewProjection[12]=-.45f;
    expect(sg_lights(renderer,&spot,1) && sg_render_camera(renderer,&frame,pair,2,0,2,1,0),
           "red spot on base camera");
    expectShadowSources(renderer,0,-1,-1,"base camera publishes before presentation");
    frame.viewProjection[12]=.45f;
    spot.colorPower[0]=0;
    spot.colorPower[1]=1;
    pair[1].world[12]=.09f;
    std::array<SGLocalLight,3> overlay{{{}, {}, spot}};
    expect(sg_lights(renderer,overlay.data(),int(overlay.size())),"overlay lights");
    expectShadowSources(renderer,0,-1,-1,"staging another light list keeps base selection");
    expect(sg_render_camera(renderer,&frame,pair,2,1,2,1,0) &&
           sg_capture(renderer,pixels.data(),w,h,w*4),"green spot on overlay camera");
    expectShadowSources(renderer,2,-1,-1,"overlay replaces base selection");
    expect(!sg_render_camera(renderer,&frame,pair,2,1,2,1,0),"invalid camera continuation");
    expectShadowSources(renderer,2,-1,-1,"failed camera keeps last successful selection");
    expect(pixel(left,2)<4 && pixel(left+36,2)>130 && pixel(left+36,1)==0,
           "overlay preserves base camera spot and shadow");
    expect(pixel(right,1)>130 && pixel(right,2)==0 && pixel(right+36,1)<4,
           "overlay replaces shadow map without stale base occlusion");

    pair[1].world[12]=-.09f;
    expect(sg_render(renderer,&frame,pair,2,0) && sg_capture(renderer,pixels.data(),w,h,w*4),
           "reuse spot after camera stack");
    expectShadowSources(renderer,2,-1,-1,"standalone camera reuses submitted lights");
    expect(pixel(right-36,1)<4 && pixel(right,1)>130 && pixel(right+36,1)>130 &&
           pixel(left+36,0)==255 && pixel(left+36,2)==0,"new frame clears both earlier footprints");
    expect(sg_lights(renderer,nullptr,0),"reset camera shadow lights");
    std::puts("Local shadows / source index 0 on base, 2 on overlay / failed camera / frame reset OK");
}
