import { describe, expect, it } from 'vitest'
import { summarizeTasks, taskProgress } from './cockpitData'

describe('cockpit live data projection', () => {
  it('projects real task states into progress without fabricated percentages', () => {
    const tasks = [
      { id: '1', state: 'passed' },
      { id: '2', state: 'fixing' },
      { id: '3', state: 'queued' },
      { id: '4', state: 'failed' },
      { id: '5', state: 'waiting_codex', report: 'worker result' },
    ]
    expect(taskProgress(tasks)).toEqual({ total: 5, completed: 2, active: 1, queued: 1, attention: 1, percent: 40 })
    expect(summarizeTasks(tasks)[0]).toMatchObject({ id: '1', state: 'passed', progress: 100 })
  })

  it('returns an empty live state when the API has no tasks', () => {
    expect(taskProgress([])).toEqual({ total: 0, completed: 0, active: 0, queued: 0, attention: 0, percent: 0 })
    expect(summarizeTasks([])).toEqual([])
  })
})
