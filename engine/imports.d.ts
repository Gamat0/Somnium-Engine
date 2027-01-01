declare module '*.wasm' {
  const bytes: Uint8Array<ArrayBuffer>
  export default bytes
}
declare module '*.lua' {
  const src: string
  export default src
}
declare module '*.md' {
  const src: string
  export default src
}
declare module '*.svg' {
  const uri: string
  export default uri
}
declare module '*.css'
declare const SOMNIUM_PLAYER: string
declare const SOMNIUM_LICENSES: string
declare const SOMNIUM_GUIDES: [string, string, string, string][]
declare const SOMNIUM_BUILD: string
declare module '*.png' {
  const uri: string
  export default uri
}
declare module '*.webp' {
  const uri: string
  export default uri
}

declare module '*.cs' {
  const src: string
  export default src
}
declare module '*.hlsl' {
  const src: string
  export default src
}
