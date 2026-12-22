// 使う分だけの Node の型。@types/node を入れずに型検査を通すため
declare module 'node:fs' {
  export function existsSync(path: string): boolean
  export function readFileSync(path: string, encoding: 'utf8'): string
  export function writeFileSync(path: string, data: string, encoding: 'utf8'): void
  export function renameSync(from: string, to: string): void
  export function mkdirSync(path: string, options: { recursive: true }): void
  export function mkdtempSync(prefix: string): string
  export function readdirSync(path: string): string[]
  export function rmSync(path: string, options: { force?: boolean; recursive?: boolean }): void
}
declare module 'node:os' {
  export function homedir(): string
  export function tmpdir(): string
}
declare module 'node:path' {
  export function join(...parts: string[]): string
  export function dirname(path: string): string
  export function isAbsolute(path: string): boolean
}
declare const process: { readonly pid: number }
