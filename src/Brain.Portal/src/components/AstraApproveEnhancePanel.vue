<script setup lang="ts">
import { computed } from 'vue'
import type { ApiTask, ApprovalRequest, ApprovalStatus } from '../api/brainClient'

const props = defineProps<{
  permissionTasks: ApiTask[]
  blockedTasks: ApiTask[]
  approvals: ApprovalRequest[]
  loadingApprovals: boolean
  approvalError: string
  submittingApprovalId?: string
}>()

const emit = defineEmits<{
  openPermission: [taskId: string]
  retryTask: [taskId: string]
  decideCodexTask: [taskId: string, decision: 'Approve' | 'Reject']
  decideApproval: [approvalId: string, status: 'approved' | 'rejected' | 'revoked']
}>()

const pendingCount = computed(() => props.approvals.filter(item => item.status === 'pending').length)

function isPermissionTask(task: ApiTask) {
  return task.state?.toLowerCase() === 'waiting_codex'
}

function statusLabel(status: ApprovalStatus): string {
  return ({ pending: 'Chờ duyệt', approved: 'Đã duyệt', rejected: 'Đã từ chối', expired: 'Hết hạn', revoked: 'Đã thu hồi' })[status]
}
</script>

<template>
  <section class="approve-enhance">
    <div class="group approval-inbox">
      <div class="group-title">
        <div><h3>Approval Inbox</h3><small>Yêu cầu bền vững theo Workspace / Project</small></div>
        <span class="pending-badge">{{ pendingCount }} chờ duyệt</span>
      </div>
      <p v-if="loadingApprovals" class="approve-empty">Đang tải yêu cầu phê duyệt…</p>
      <p v-else-if="approvalError" class="approval-error" role="alert">{{ approvalError }}</p>
      <p v-else-if="approvals.length === 0" class="approve-empty">Chưa có yêu cầu phê duyệt trong Project này.</p>
      <article v-for="approval in approvals" :key="approval.id" class="approval-row" data-approval-row>
        <div class="approval-main">
          <div class="approval-heading">
            <span class="action-type">{{ approval.actionType }}</span>
            <strong>{{ approval.target }}</strong>
            <span class="status" :class="approval.status">{{ statusLabel(approval.status) }}</span>
          </div>
          <p>{{ approval.reason || 'Không có ghi chú.' }}</p>
          <small>Hash {{ approval.actionHash.slice(0, 12) }}… · {{ approval.actor }} · {{ new Date(approval.updatedAt).toLocaleString('vi-VN') }}</small>
          <details v-if="approval.decisions?.length" class="decision-history">
            <summary>Lịch sử quyết định · {{ approval.decisions.length }}</summary>
            <div v-for="decision in approval.decisions" :key="decision.id">
              <b>{{ statusLabel(decision.status) }}</b> · {{ decision.actor }} — {{ decision.reason }}
            </div>
          </details>
        </div>
        <div class="approve-actions">
          <button v-if="approval.status === 'pending'" type="button" :disabled="submittingApprovalId === approval.id" :data-approve-request="approval.id" @click="emit('decideApproval', approval.id, 'approved')">{{ submittingApprovalId === approval.id ? 'Đang lưu…' : 'Duyệt' }}</button>
          <button v-if="approval.status === 'pending'" type="button" class="danger" :disabled="submittingApprovalId === approval.id" :data-reject-request="approval.id" @click="emit('decideApproval', approval.id, 'rejected')">Từ chối</button>
          <button v-if="approval.status === 'approved'" type="button" class="danger" :disabled="submittingApprovalId === approval.id" :data-revoke-request="approval.id" @click="emit('decideApproval', approval.id, 'revoked')">{{ submittingApprovalId === approval.id ? 'Đang lưu…' : 'Thu hồi' }}</button>
        </div>
      </article>
    </div>

    <div class="group">
      <h3>Quyền task hiện tại</h3>
      <p v-if="permissionTasks.length === 0" class="approve-empty">Không có yêu cầu quyền task chờ xử lý.</p>
      <div v-for="task in permissionTasks" :key="task.id" class="task-row">
        <div><strong>{{ task.id }}</strong><small>{{ task.state }} · {{ task.workerId || 'không worker' }}</small></div>
        <div class="approve-actions">
          <button type="button" @click="emit('openPermission', task.id)">Approve</button>
          <button type="button" @click="emit('retryTask', task.id)">Retry</button>
        </div>
      </div>
    </div>

    <div class="group">
      <h3>Blocked / can thiệp</h3>
      <p v-if="blockedTasks.length === 0" class="approve-empty">Không có task blocked.</p>
      <div v-for="task in blockedTasks" :key="task.id" class="task-row">
        <div><strong>{{ task.id }}</strong><small>{{ task.state }}</small></div>
        <div class="approve-actions">
          <button v-if="isPermissionTask(task)" type="button" @click="emit('decideCodexTask', task.id, 'Approve')">Approve</button>
          <button v-if="isPermissionTask(task)" type="button" class="danger" @click="emit('decideCodexTask', task.id, 'Reject')">Reject</button>
          <button v-if="!isPermissionTask(task)" type="button" @click="emit('retryTask', task.id)">Retry</button>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.approve-enhance{padding:14px;color:#dbe7ff;overflow:auto}.group{margin-bottom:16px;padding:13px;border:1px solid #1e3359;border-radius:10px;background:#09152b}.group h3{margin:0 0 8px;font-size:12px;color:#67e8f9;text-transform:uppercase;letter-spacing:.08em}.group-title{display:flex;justify-content:space-between;align-items:flex-start;gap:12px}.group-title h3{margin-bottom:3px}.group-title small,.approve-empty{color:#8ea0bf;font-size:12px}.pending-badge{padding:4px 8px;border:1px solid #7c3aed;border-radius:999px;background:#251151;color:#c4b5fd;font:10px var(--font-mono)}.approval-error{padding:9px;border:1px solid #7f1d1d;border-radius:7px;background:#3f0a13;color:#fda4af}.approval-row,.task-row{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:12px;padding:12px 0;border-top:1px solid #1e3359}.approval-row:first-of-type{margin-top:10px}.approval-heading{display:flex;align-items:center;gap:8px;flex-wrap:wrap}.approval-heading strong{color:#f8fbff}.action-type{padding:3px 6px;border-radius:5px;background:#0d3047;color:#67e8f9;font:700 9px var(--font-mono);text-transform:uppercase}.status{font:700 10px var(--font-mono);color:#fbbf24}.status.approved{color:#34d399}.status.rejected,.status.revoked,.status.expired{color:#fb7185}.approval-main p{margin:6px 0;color:#b7c7df;font-size:12px}.approval-main small,.task-row small{display:block;color:#8ea0bf;font-size:10px}.decision-history{margin-top:8px;color:#8ea0bf;font-size:11px}.decision-history summary{cursor:pointer;color:#67e8f9}.decision-history div{padding-top:6px}.approve-actions{display:flex;gap:6px;align-items:center}button{padding:0 10px;height:29px;border:1px solid #155e75;border-radius:6px;background:#0c3147;color:#e5eefc}button:hover:not(:disabled){border-color:#22d3ee}button:disabled{cursor:wait;opacity:.58}.danger{border-color:#7f1d1d;background:#3f101c;color:#fecdd3}@media(max-width:700px){.approval-row,.task-row{grid-template-columns:1fr}.approve-actions{justify-content:flex-start}}
</style>
