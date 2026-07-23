import { describe, expect, it } from 'vitest'
import { clampCharacterPosition } from './floatingCharacterPosition'

describe('floating character position', () => {
  it('keeps the widget inside the visible viewport', () => {
    expect(clampCharacterPosition({ x: 1900, y: 1000 }, { width: 1920, height: 1080 }, { width: 260, height: 330 }))
      .toEqual({ x: 1648, y: 738 })
    expect(clampCharacterPosition({ x: -50, y: -80 }, { width: 1920, height: 1080 }, { width: 260, height: 330 }))
      .toEqual({ x: 12, y: 12 })
  })
})
