import type { ApiTask } from '../api/brainClient'

export interface TaskProgress {
  total: number
  completed: number
  active: number
  queued: number
  attention: number
  percent: number
}

export interface TaskSummary extends ApiTask {
  progress: number
}

function normalizedState(task: ApiTask): string {
  return task.state.trim().toLowerCase()
}

function isCompleted(task: ApiTask): boolean {
  const state = normalizedState(task)
  return ['passed', 'completed'].includes(state) || (state === 'waiting_codex' && Boolean(task.report?.trim()))
}

function isQueued(state: string): boolean {
  return ['queued', 'pending'].includes(state)
}

function needsAttention(state: string): boolean {
  return ['failed', 'blocked'].includes(state)
}

export function taskProgress(tasks: readonly ApiTask[]): TaskProgress {
  const completed = tasks.filter(isCompleted).length
  const queued = tasks.filter(task => isQueued(normalizedState(task))).length
  const attention = tasks.filter(task => needsAttention(normalizedState(task))).length
  const active = tasks.length - completed - queued - attention
  return {
    total: tasks.length,
    completed,
    active,
    queued,
    attention,
    percent: tasks.length ? Math.round((completed / tasks.length) * 100) : 0,
  }
}

export function summarizeTasks(tasks: readonly ApiTask[]): TaskSummary[] {
  return tasks.map(task => {
    const state = normalizedState(task)
    const progress = isCompleted(task) ? 100 : isQueued(state) || needsAttention(state) ? 0 : 50
    return { ...task, progress }
  })
}
