-- Somnium • API pública para o jogo. O arquivo do usuário é carregado separadamente.
local call = somnium
somnium = nil
function time() return call("time") end
function key(k) return call("key",k) ~= 0 end
function pressed(k) return call("pressed",k) ~= 0 end
function axis(name) return call("axis",name) end
function get(k,object) return call("get."..k,object or "") end
function set(k,v,object) call("set."..k,object or "",v) end
function position(name) return get("x",name), get("y",name), get("z",name) end
function move(x,y,z,name) call("move",name,x,y,z) end
function rotate(x,y,z,name) call("rotate",name,x,y,z) end
function velocity(x,y,z,name) call("velocity",name,x,y,z) end
function impulse(x,y,z,name) call("impulse",name,x,y,z) end
function color(hex,name) call("color."..hex,name) end
function play(name) call("sound",name) end
function animate(name) call("animate",name) end
function show(text,seconds) call("message",tostring(text),seconds or 2) end
function print(...) local t={...}; for i=1,#t do t[i]=tostring(t[i]) end; call("log",table.concat(t,"  ")) end
function score(points) return call("score","",points or 0) end
function damage(points) call("damage","",points or 1) end
function save(k,value) return call("save",k,value) ~= 0 end
function restore(k) return call("restore",k) end
function variable(k,value) return call(value and "write" or "read", k, value) end
function enable(name,on) call(on==false and "disable" or "enable",name) end
function destroy(name) call("destroy",name) end
function spawn(prefab,x,y,z) call("spawn",prefab,x,y,z) end
function scene(name) call("scene",name) end
function restart() call("restart") end
function win(text) call("win",text) end
function lose(text) call("lose",text) end
function aimed(name,limit) return call("aim",name,limit or 100) ~= 0 end
function range(name) return call("distance",name) end
function pointer() return call("mx"), call("my") end
