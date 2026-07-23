export interface Point { x: number; y: number }
export interface Size { width: number; height: number }

const EDGE_GAP = 12

export function clampCharacterPosition(position: Point, viewport: Size, widget: Size): Point {
  return {
    x: Math.max(EDGE_GAP, Math.min(position.x, viewport.width - widget.width - EDGE_GAP)),
    y: Math.max(EDGE_GAP, Math.min(position.y, viewport.height - widget.height - EDGE_GAP)),
  }
}

export const FLOATING_CHARACTER_POSITION_KEY = 'astra.codex-character.position.v2'
