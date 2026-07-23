import { describe, expect, it } from 'vitest'
import { readFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'

function portalSourceFiles(directory: string): string[] {
  return readdirSync(directory, { withFileTypes: true }).flatMap(entry => {
    const path = join(directory, entry.name)
    return entry.isDirectory() ? portalSourceFiles(path) : /\.(vue|ts|css)$/.test(entry.name) ? [path] : []
  })
}

describe('Portal UTF-8 copy', () => {
  it('detects a representative mojibake sequence', () => {
    const mojibake = /(?:\u00c3[\u0080-\u00bf]|\u00c2[\u0080-\u00bf]|\u00e2[\u20ac\u0080-\u00bf][\u0080-\uffff])/u
    const malformedVietnamese = String.fromCodePoint(0x4b, 0x68, 0x00c3, 0x00b4, 0x6e, 0x67)

    expect(mojibake.test(malformedVietnamese)).toBe(true)
  })

  it('does not ship common UTF-8 mojibake sequences', () => {
    const sourceRoot = join(process.cwd(), 'src')
    const mojibake = /(?:\u00c3[\u0080-\u00bf]|\u00c2[\u0080-\u00bf]|\u00e2[\u20ac\u0080-\u00bf][\u0080-\uffff])/u
    const offenders = portalSourceFiles(sourceRoot).filter(path => mojibake.test(readFileSync(path, 'utf8')))

    expect(offenders).toEqual([])
  })
})
