import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const source = readFileSync(resolve(process.cwd(), 'vite.config.ts'), 'utf8')

describe('Portal development API integration', () => {
  it('proxies Brain API requests to the local backend', () => {
    expect(source).toContain("'/brain-api'")
    expect(source).toContain("target: 'http://127.0.0.1:5070'")
    expect(source).toContain("rewrite: path => path.replace(/^\\/brain-api/, '')")
  })
})
