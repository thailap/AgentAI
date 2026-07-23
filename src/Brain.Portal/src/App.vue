<script setup lang="ts">
import {
  computed,
  nextTick,
  onBeforeUnmount,
  onMounted,
  reactive,
  ref,
  watch,
} from "vue";
import AstraVoiceOrb from "./components/AstraVoiceOrb.vue";
import AstraBrainCore from "./components/AstraBrainCore.vue";
import FloatingCodexCharacter from "./components/FloatingCodexCharacter.vue";
import AstraInterviewModal from "./components/AstraInterviewModal.vue";
import PermissionApprovalModal from "./components/PermissionApprovalModal.vue";
import AstraWorkflowCanvas from "./components/AstraWorkflowCanvas.vue";
import AstraApproveEnhancePanel from "./components/AstraApproveEnhancePanel.vue";
import AstraResearchTimeline from "./components/AstraResearchTimeline.vue";
import AstraDocumentCenterModal from "./components/AstraDocumentCenterModal.vue";
import AstraSetupModal from "./components/AstraSetupModal.vue";
import { activateAstraSkill } from "./components/astraSkillRuntime";
import { useLiveTasks } from "./composables/useLiveTasks";
import { summarizeTasks, taskProgress } from "./components/cockpitData";
import {
  repairMojibake,
  approvalActionHash,
  conversationReportText,
  createBrainClient,
  findConversationTask,
  isConversationResultReady,
  type ApiTask,
  type AstraEvolutionProfileDto,
  type AstraInterviewSessionDto,
  type ProviderConfiguration,
  type ProviderConnectionInput,
  type ProviderKind,
  type WikiDocument,
  type WorkspaceOption,
  type ProjectOption,
  type LocalProjectOption,
  type ConversationAttachment,
  type ConversationTopic,
  type RuntimeSummary,
  type CodexTaskDecisionRequest,
  type ApprovalRequest,
  type ApprovalActionType,
} from "./api/brainClient";

const apiBase = import.meta.env.VITE_BRAIN_API_BASE || "/brain-api";
const scope = reactive({
  workspaceId:
    import.meta.env.VITE_BRAIN_WORKSPACE_ID ||
    "00000000-0000-0000-0000-000000000001",
  projectId: import.meta.env.VITE_BRAIN_PROJECT_ID || "astra-global",
});
try {
  const saved = JSON.parse(window.localStorage.getItem("astra.scope.v1") || "null") as Partial<typeof scope> | null;
  if (saved?.workspaceId && saved?.projectId) {
    scope.workspaceId = saved.workspaceId;
    scope.projectId = saved.projectId;
  }
} catch { /* Ignore malformed local scope; environment defaults remain safe. */ }
watch(() => [scope.workspaceId, scope.projectId], (value) => {
  try { window.localStorage.setItem("astra.scope.v1", JSON.stringify({ workspaceId: value[0], projectId: value[1] })); } catch { /* Storage may be disabled. */ }
});
const client = createBrainClient(apiBase);
const live = useLiveTasks(apiBase, scope);
const workspaceOptions = ref<WorkspaceOption[]>([]);
const projectOptions = ref<ProjectOption[]>([]);
const scopeLoading = ref(false);
const scopeDialogOpen = ref(false);
const localRoot = ref("D:\\Project\\AGGROW");
const localProjects = ref<LocalProjectOption[]>([]);
const selectedLocalProjectId = ref("");
const localScanMessage = ref("");
const localScanLoading = ref(false);
const draft = ref("");
const sending = ref(false);
const conversationId = ref<string>();
const conversationTopics = ref<ConversationTopic[]>([]);
const historyOpen = ref(false);
const historyQuery = ref("");
const historyLoading = ref(false);
const transcript = ref<HTMLElement | null>(null);
const messages = ref([
  {
    from: "Astra",
    text: "Không gian đã sẵn sàng. Bạn muốn điều phối việc gì?",
    time: "",
  },
]);
const interview = ref<AstraInterviewSessionDto | null>(null);
const interviewSubmitting = ref(false);
const interviewError = ref("");
const wikiDocuments = ref<WikiDocument[]>([]);
const documentCenterOpen = ref(false);
const selectedDocument = ref<WikiDocument | null>(null);
const documentLoading = ref(false);
const documentError = ref("");
const setupOpen = ref(false);
const testingProvider = ref("");
const savingProvider = ref("");
const micStatus = ref("Chưa kiểm tra");
const providers = ref<ProviderConfiguration[]>([]);
const evolutionProfile = ref<AstraEvolutionProfileDto>();
const cockpitError = ref("");
const runtimeSummary = ref<RuntimeSummary>();
const now = ref(new Date());
const selectedModel = ref<"astra" | "code">("astra");
const centerTab = ref<"chat" | "workflow" | "approve" | "enhance" | "research">("chat");
const webUrl = ref("");
const webFrameUrl = ref("");
const webOpen = ref(false);
const attachment = ref<ConversationAttachment>();
const attachmentInput = ref<HTMLInputElement | null>(null);
const pasteHint = ref("");
const permissionRequest = ref<{ taskId: string; permission: string }>();
const permissionSubmitting = ref(false);
const permissionError = ref("");
const actionError = ref("");
const approvals = ref<ApprovalRequest[]>([]);
const approvalsLoading = ref(false);
const approvalError = ref("");
const approvalSubmittingId = ref("");
const leftWidth = ref(280);
const rightWidth = ref(360);
const resizing = ref<"left" | "right" | null>(null);
const shellStyle = computed(() => ({
  gridTemplateColumns: `${leftWidth.value}px 8px minmax(520px,1fr) 8px ${rightWidth.value}px`,
}));
const cockpitTasks = computed(() => summarizeTasks(live.tasks.value));
const activeWork = computed(() => {
  const task = live.tasks.value.find(item => ['implementing','self_review','fixing','waiting_codex','leased'].includes(item.state.toLowerCase()));
  if (!task) return undefined;
  const state = task.state.toLowerCase();
  const phase = state === 'implementing' ? 'Đang triển khai' : state === 'self_review' ? 'Đang tự kiểm tra' : state === 'fixing' ? 'Đang tạo Fix Cycle' : state === 'waiting_codex' ? 'Đang chờ Codex review' : 'Đang nhận task';
  return { phase, title: label(task), progress: state === 'implementing' ? 50 : state === 'self_review' ? 75 : state === 'fixing' ? 60 : 25 };
});
const blockedTasks = computed(() =>
  cockpitTasks.value.filter((task) =>
    ["blocked", "fixing"].includes(task.state.toLowerCase()),
  ),
);
const permissionRequiredTasks = computed(() =>
  blockedTasks.value.filter((task) =>
    (task.report ?? "").toLowerCase().includes("permission-required:"),
  ),
);
const progress = computed(() => taskProgress(live.tasks.value));
const projectName = computed(
  () =>
    projectOptions.value.find((item) => item.id === scope.projectId)?.name ??
    (scope.projectId === "astra-global" ? "Astra Global" : scope.projectId),
);
const selectedLocalProject = computed(() =>
  localProjects.value.find((item) => item.id === selectedLocalProjectId.value),
);
const activeProjectMetadata = computed(() =>
  projectOptions.value.find((item) => item.id === scope.projectId),
);
const knowledgeScope = computed(() => {
  const projectId = activeProjectMetadata.value?.projectId;
  return projectId ? { workspaceId: scope.workspaceId, projectId } : undefined;
});
const activeProvider = computed(() => {
  const id = selectedModel.value === "code" ? "codex-local" : "antigravity-cli";
  return providers.value.find((item) => item.id === id);
});
const clockText = computed(() =>
  now.value.toLocaleTimeString("vi-VN", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  }),
);
const readinessText = computed(() => {
  if (!activeProvider.value) return "Chưa có dữ liệu";
  if (activeProvider.value.status === "ready") return "Ready";
  if (activeProvider.value.status === "error") return "Lỗi kết nối";
  return activeProvider.value.configured ? "Chưa kiểm tra" : "Chưa cấu hình";
});
const codexScore = computed(() =>
  progress.value.total
    ? ((progress.value.completed / progress.value.total) * 10).toFixed(1)
    : "—",
);
const activeAgents = computed(() => {
  const roles = [
    { name: "Astra Agent", role: "Phân tích & tổng hợp", tone: "success" },
    { name: "Code Agent", role: "Kiểm tra & đối chiếu", tone: "cyan" },
    { name: "Data Agent", role: "Thu thập & chuẩn hóa", tone: "violet" },
  ];
  return roles.map((agent, index) => ({
    ...agent,
    worker: runtimeSummary.value?.workers[index],
    load: cockpitTasks.value[index]?.progress ?? 0,
  }));
});
function percent(value: number, total: number): number {
  return total ? Math.round((value / total) * 100) : 0;
}
function label(task: ApiTask): string {
  return task.title || task.text || task.id;
}
function taskTone(task: ApiTask): string {
  const state = task.state.toLowerCase();
  return ["passed", "completed"].includes(state)
    ? "success"
    : ["failed", "blocked"].includes(state)
      ? "warning"
      : "cyan";
}
function taskTime(value?: string): string {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? "—"
    : date.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" });
}
function permissionFromReport(task: ApiTask): string {
  if (!task.report) return "unsandboxed";
  const marker = "permission-required:";
  const source = task.report.toLowerCase();
  const index = source.indexOf(marker);
  if (index < 0) return "unsandboxed";
  return (
    repairMojibake(
      task.report
        .slice(index + marker.length)
        .split(/[\r\n]/)[0]
        .trim(),
    ) || "unsandboxed"
  );
}
function actionReason(task: ApiTask): string {
  if (task.state.toLowerCase() === "fixing") return "Worker đang thử sửa task";
  if ((task.report ?? "").toLowerCase().includes("permission-required:"))
    return `Yêu cầu quyền: ${permissionFromReport(task)}`;
  return `Trạng thái: ${task.state}`;
}
function openPermissionModal(task: ApiTask): void {
  permissionRequest.value = {
    taskId: task.id,
    permission: permissionFromReport(task),
  };
  permissionError.value = "";
  actionError.value = "";
  void ensurePermissionApproval(task.id, permissionFromReport(task)).catch((error) => {
    permissionError.value = `Không thể ghi yêu cầu quyền vào Approval Inbox: ${(error as Error).message}`;
  });
}
async function ensurePermissionApproval(taskId: string, permission: string): Promise<ApprovalRequest> {
  const target = `task:${taskId}:permission:${permission}`;
  const actionHash = await approvalActionHash(scope, "permission", target);
  const current = approvals.value.find(item => item.actionType === "permission" && item.actionHash === actionHash && ["pending", "approved"].includes(item.status));
  if (current) return current;
  const created = await client.createApproval(scope, {
    actionType: "permission",
    actionHash,
    target,
    actor: "astra",
    reason: `Task ${taskId} yêu cầu quyền ${permission}.`,
    traceId: taskId,
    correlationId: `permission-${taskId}`,
    idempotencyKey: `permission-request-${taskId}-${actionHash}`,
  });
  approvals.value = await client.listApprovals(scope);
  return created;
}
async function refreshCockpitData(): Promise<void> {
  cockpitError.value = "";
  approvalsLoading.value = approvals.value.length === 0;
  approvalError.value = "";
  const wikiPromise = knowledgeScope.value
    ? client.listWikiDocuments(knowledgeScope.value)
    : Promise.resolve<WikiDocument[]>([]);
  const runtimePromise =
    typeof client.getRuntimeSummary === "function"
      ? client.getRuntimeSummary(scope)
      : Promise.resolve<RuntimeSummary>({
          totalTasks: 0,
          activeTasks: 0,
          queuedTasks: 0,
          completedTasks: 0,
          failedTasks: 0,
          activeWorkers: 0,
          workers: [],
        });
  const results = await Promise.allSettled([
    wikiPromise,
    client.listProviders(scope),
    client.getAstraEvolution(),
    runtimePromise,
    client.listApprovals(scope),
  ]);
  if (results[0].status === "fulfilled") wikiDocuments.value = results[0].value;
  if (results[1].status === "fulfilled") providers.value = results[1].value;
  if (results[2].status === "fulfilled")
    evolutionProfile.value = results[2].value;
  if (results[3].status === "fulfilled")
    runtimeSummary.value = results[3].value;
  if (results[4].status === "fulfilled") approvals.value = results[4].value;
  else approvalError.value = "Không thể tải Approval Inbox của Project hiện tại.";
  approvalsLoading.value = false;
  if (results.some((result) => result.status === "rejected"))
    cockpitError.value = "Một số nguồn dữ liệu chưa đồng bộ.";
}
async function openDocumentCenter(): Promise<void> {
  selectedDocument.value = null;
  documentError.value = "";
  documentCenterOpen.value = true;
  if (!wikiDocuments.value.length) await refreshCockpitData();
}
async function selectDocument(id: string): Promise<void> {
  if (!knowledgeScope.value) {
    documentError.value = "Project hiện tại chưa có GUID để tải tài liệu.";
    return;
  }
  documentLoading.value = true;
  documentError.value = "";
  try { selectedDocument.value = await client.getWikiDocument(knowledgeScope.value, id); }
  catch { documentError.value = "Không thể tải nội dung tài liệu trong scope hiện tại."; }
  finally { documentLoading.value = false; }
}
async function testSetupProvider(id: ProviderKind): Promise<void> {
  testingProvider.value = id;
  try {
    const updated = await client.testProvider(id, scope);
    providers.value = providers.value.map(item => item.id === id ? updated : item);
  } finally { testingProvider.value = ""; }
}
async function configureSetupProvider(id: ProviderKind, input: ProviderConnectionInput): Promise<void> {
  savingProvider.value = id;
  actionError.value = "";
  try {
    const updated = await client.configureProvider(id, input);
    providers.value = providers.value.map(item => item.id === id ? updated : item);
  } catch (error) {
    actionError.value = `Không thể lưu kết nối ${id}: ${(error as Error).message}`;
  } finally { savingProvider.value = ""; }
}
async function requestSetupApproval(packageName: string): Promise<void> {
  setupOpen.value = false;
  centerTab.value = "approve";
  actionError.value = "";
  try {
    const actionType: ApprovalActionType = packageName.toLowerCase().includes("mcp") ? "mcp" : "skill";
    const actionHash = await approvalActionHash(scope, actionType, packageName);
    const correlationId = globalThis.crypto?.randomUUID?.() ?? `setup-${Date.now().toString(36)}`;
    await client.createApproval(scope, {
      actionType,
      actionHash,
      target: packageName,
      actor: "astra",
      reason: "Yêu cầu cài đặt từ Setup Center; chưa có mutation nào được thực hiện.",
      correlationId,
    });
    approvals.value = await client.listApprovals(scope);
  } catch (error) {
    actionError.value = `Không thể tạo yêu cầu phê duyệt Skill/MCP: ${(error as Error).message}`;
  }
}
async function decideApprovalById(id: string, status: "approved" | "rejected" | "revoked"): Promise<void> {
  const request = approvals.value.find(item => item.id === id);
  if (!request) return;
  approvalError.value = "";
  approvalSubmittingId.value = id;
  try {
    await client.decideApproval(scope, id, {
      status,
      actionHash: request.actionHash,
      actor: "human-owner",
      reason: status === "approved" ? "Phê duyệt trên Astra Portal." : status === "rejected" ? "Từ chối trên Astra Portal." : "Thu hồi trên Astra Portal.",
      rollbackReference: request.rollbackReference,
    });
    approvals.value = await client.listApprovals(scope);
  } catch (error) {
    approvalError.value = `Không thể ghi quyết định phê duyệt: ${(error as Error).message}`;
  } finally {
    approvalSubmittingId.value = "";
  }
}
async function loadScopeOptions(): Promise<void> {
  scopeLoading.value = true;
  try {
    workspaceOptions.value = await client.listWorkspaces();
    if (workspaceOptions.value.some((item) => item.id === scope.workspaceId))
      projectOptions.value = await client.listProjects(scope.workspaceId);
  } catch {
    workspaceOptions.value = [];
    projectOptions.value = [];
  } finally {
    scopeLoading.value = false;
  }
}
async function selectWorkspace(): Promise<void> {
  const projects = await client.listProjects(scope.workspaceId);
  projectOptions.value = projects;
  if (projects.length && !projects.some((item) => item.id === scope.projectId))
    scope.projectId = projects[0].id;
  await refreshScope();
}
async function refreshScope(): Promise<void> {
  selectedDocument.value = null;
  documentCenterOpen.value = false;
  interview.value = null;
  conversationId.value = undefined;
  messages.value = [{ from: "Astra", text: "Không gian đã sẵn sàng. Bạn muốn điều phối việc gì?", time: "" }];
  await Promise.all([
    live.refresh(),
    refreshInterview().catch(() => undefined),
    refreshCockpitData(),
    refreshConversationTopics(),
  ]);
}
async function refreshConversationTopics(): Promise<void> {
  historyLoading.value = true;
  try {
    conversationTopics.value = await client.listConversations(scope, historyQuery.value);
    if (!historyQuery.value && !conversationId.value && conversationTopics.value.length)
      await openConversation(conversationTopics.value[0]);
  }
  finally { historyLoading.value = false; }
}
async function openConversation(topic: ConversationTopic): Promise<void> {
  const history = await client.getConversationMessages(scope, topic.id);
  conversationId.value = topic.id;
  messages.value = history.map((item) => ({
    from: item.role === "user" ? "Bạn" : "Astra",
    text: item.role === "assistant" ? conversationReportText(item.content) : item.content,
    time: new Date(item.createdAt).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" }),
  }));
  historyOpen.value = false;
  await nextTick();
  transcript.value?.scrollTo({ top: transcript.value.scrollHeight });
}
async function archiveConversation(topic: ConversationTopic): Promise<void> {
  await client.updateConversation(scope, topic.id, { archived: true });
  if (conversationId.value === topic.id) conversationId.value = undefined;
  await refreshConversationTopics();
}
async function renameConversation(topic: ConversationTopic): Promise<void> {
  const title = window.prompt("Tên chủ đề mới", topic.title)?.trim();
  if (!title || title === topic.title) return;
  await client.updateConversation(scope, topic.id, { title });
  await refreshConversationTopics();
}
async function selectProject(): Promise<void> {
  await refreshScope();
}
async function scanLocalProjects(): Promise<void> {
  localScanLoading.value = true;
  localScanMessage.value = "";
  try {
    localProjects.value = await client.listLocalProjects(localRoot.value);
    selectedLocalProjectId.value = localProjects.value.some(
      (item) => item.id === scope.projectId,
    )
      ? scope.projectId
      : "";
    localScanMessage.value = localProjects.value.length
      ? `Đã tìm thấy ${localProjects.value.length} project.`
      : "Không tìm thấy project trong thư mục này.";
  } catch (error) {
    localProjects.value = [];
    selectedLocalProjectId.value = "";
    const detail = (error as Error).message;
    localScanMessage.value = detail.includes("Unexpected token")
      ? "Brain API chưa chạy hoặc proxy /brain-api chưa kết nối."
      : `Không thể quét project local: ${detail}`;
  } finally {
    localScanLoading.value = false;
  }
}
async function selectLocalProject(project: LocalProjectOption): Promise<void> {
  localScanLoading.value = true;
  try {
    const mapped = await client.mapLocalProject(scope.workspaceId, project);
    // The folder explorer uses the scanner's local id while runtime scope uses
    // the persisted slug returned by the mapping API.
    selectedLocalProjectId.value = project.id;
    scope.projectId = mapped.id;
    const existingIndex = projectOptions.value.findIndex((item) => item.id === mapped.id);
    if (existingIndex >= 0) projectOptions.value[existingIndex] = mapped;
    else projectOptions.value.push(mapped);
    localScanMessage.value = `Đang dùng ${mapped.name} tại ${mapped.localPath}`;
    await refreshScope();
  } catch (error) {
    localScanMessage.value = `Không thể ánh xạ project local: ${(error as Error).message}`;
  } finally {
    localScanLoading.value = false;
  }
}
async function refreshInterview(): Promise<void> {
  interview.value = await client.getActiveInterview(scope);
}
async function answerInterview(answer: string): Promise<void> {
  if (!interview.value) return;
  interviewSubmitting.value = true;
  interviewError.value = "";
  try {
    await client.answerInterview(scope, interview.value.id, answer);
    interview.value = null;
  } catch (error) {
    interviewError.value = `Không thể lưu câu trả lời: ${(error as Error).message}`;
  } finally {
    interviewSubmitting.value = false;
  }
}
async function waitForAnswer(taskId: string, conversationKey?: string): Promise<ApiTask> {
  // AGY/Codex tasks may legitimately take longer than the old 30s UI cutoff.
  // Keep polling the persisted task instead of presenting a false timeout.
  // Match the local AGY runner's five-minute execution budget so the UI does
  // not claim a timeout while the durable worker is still processing.
  for (let attempt = 0; attempt < 360; attempt++) {
    try {
      const task = await client.getTask(scope, taskId);
      if (isConversationResultReady(task)) return task;
    } catch (error) {
      // Terminal tasks can be compacted from the queue after their report is
      // persisted. Recover the assistant response from the durable conversation
      // instead of surfacing a false http_404 to the user.
      if (conversationKey && String((error as Error).message).includes("http_404")) {
        const history = await client.getConversationMessages(scope, conversationKey);
        const recovered = findConversationTask(taskId, history);
        if (recovered) return recovered;
        // Queue compaction and conversation persistence are separate writes.
        // Keep polling while the assistant message is still catching up so a
        // transient task 404 never reaches the chat as the final result.
        continue;
      }
      throw error;
    }
    await new Promise((resolve) => window.setTimeout(resolve, 1000));
  }
  throw new Error("astra_response_timeout");
}
async function approvePermission(): Promise<void> {
  if (!permissionRequest.value) return;
  const pendingPermission = permissionRequest.value;
  permissionSubmitting.value = true;
  permissionError.value = "";
  try {
    const approval = await ensurePermissionApproval(pendingPermission.taskId, pendingPermission.permission);
    if (approval.status === "pending") {
      await client.decideApproval(scope, approval.id, {
        status: "approved",
        actionHash: approval.actionHash,
        actor: "human-owner",
        reason: "Cấp quyền task từ Permission Approval popup.",
        rollbackReference: `task:${pendingPermission.taskId}:permission:${pendingPermission.permission}`,
      });
      approvals.value = await client.listApprovals(scope);
    }
    await client.approveTaskPermission(
      scope,
      pendingPermission.taskId,
      pendingPermission.permission,
      approval.actionHash,
    );
    const task = await waitForAnswer(pendingPermission.taskId);
    messages.value.push({
      from: "Astra",
      text: conversationReportText(task.report),
      time: new Date().toLocaleTimeString("vi-VN", {
        hour: "2-digit",
        minute: "2-digit",
      }),
    });
    permissionRequest.value = undefined;
    await live.refresh();
    await refreshCockpitData();
    await refreshConversationTopics();
  } catch (error) {
    permissionError.value = `Không thể cấp quyền: ${(error as Error).message}`;
  } finally {
    permissionSubmitting.value = false;
  }
}
async function rejectPermission(): Promise<void> {
  if (!permissionRequest.value) return;
  const pendingPermission = permissionRequest.value;
  permissionSubmitting.value = true;
  permissionError.value = "";
  try {
    const approval = await ensurePermissionApproval(pendingPermission.taskId, pendingPermission.permission);
    if (approval.status === "pending") {
      await client.decideApproval(scope, approval.id, {
        status: "rejected",
        actionHash: approval.actionHash,
        actor: "human-owner",
        reason: "Từ chối cấp quyền task từ Permission Approval popup.",
      });
      approvals.value = await client.listApprovals(scope);
    }
    permissionRequest.value = undefined;
  } catch (error) {
    permissionError.value = `Không thể ghi quyết định từ chối: ${(error as Error).message}`;
  } finally {
    permissionSubmitting.value = false;
  }
}
async function retryTask(task: ApiTask): Promise<void> {
  actionError.value = "";
  try {
    await client.retryTask(scope, task.id);
    await live.refresh();
    await refreshCockpitData();
  } catch (error) {
    actionError.value = `Không thể retry task ${task.id}: ${(error as Error).message}`;
    messages.value.push({
      from: "Astra",
      text: actionError.value,
      time: new Date().toLocaleTimeString("vi-VN", {
        hour: "2-digit",
        minute: "2-digit",
      }),
    });
  }
}

function taskById(taskId: string): ApiTask | undefined {
  return cockpitTasks.value.find((task) => task.id === taskId);
}

function openPermissionByTaskId(taskId: string): void {
  const task = taskById(taskId);
  if (task) openPermissionModal(task);
}

async function retryByTaskId(taskId: string): Promise<void> {
  const task = taskById(taskId);
  if (task) await retryTask(task);
}

async function decideCodexTask(
  task: ApiTask,
  decision: "Approve" | "Reject",
  reason?: string,
): Promise<void> {
  const request: CodexTaskDecisionRequest = {
    taskId: task.id,
    decision,
    codexClientId: "astra-portal",
    correlationId: crypto.randomUUID(),
    reason,
  };
  await client.decideCodexTask(scope, request);
  await live.refresh();
}

async function decideCodexByTaskId(
  taskId: string,
  decision: string,
): Promise<void> {
  const task = taskById(taskId);
  if (task)
    await decideCodexTask(task, decision === "Reject" ? "Reject" : "Approve");
}
async function send(): Promise<void> {
  const text = draft.value.trim();
  if (!text) return;
  const attachmentNote = attachment.value
    ? `\n📎 ${attachment.value.name}`
    : "";
  messages.value.push({
    from: "Bạn",
    text: `${text}${attachmentNote}`,
    time: new Date().toLocaleTimeString("vi-VN", {
      hour: "2-digit",
      minute: "2-digit",
    }),
  });
  draft.value = "";
  sending.value = true;
  if (await openRequestedMedia(text)) {
    messages.value.push({
      from: "Astra",
      text: "Đã mở nhạc ngay trong Web Controller.",
      time: new Date().toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" }),
    });
    sending.value = false;
    await nextTick();
    return;
  }
  activateAstraSkill(selectedModel.value === "code" ? "code" : "core");
  try {
    const accepted = await client.sendMessage(
      scope,
      text,
      conversationId.value,
      undefined,
      selectedModel.value === "code" ? "codex" : "astra",
      attachment.value,
    );
    conversationId.value = accepted.conversationId;
    await refreshInterview();
    const task = await waitForAnswer(accepted.taskId, accepted.conversationId);
    messages.value.push({
      from: "Astra",
      text: conversationReportText(task.report),
      time: new Date().toLocaleTimeString("vi-VN", {
        hour: "2-digit",
        minute: "2-digit",
      }),
    });
    if (task.report?.includes("permission-required:unsandboxed")) {
      permissionRequest.value = { taskId: task.id, permission: "unsandboxed" };
      permissionError.value = "";
    }
    await live.refresh();
    await refreshCockpitData();
  } catch (error) {
    messages.value.push({
      from: "Astra",
      text: `Không thể hoàn tất yêu cầu: ${(error as Error).message}`,
      time: new Date().toLocaleTimeString("vi-VN", {
        hour: "2-digit",
        minute: "2-digit",
      }),
    });
  } finally {
    sending.value = false;
    attachment.value = undefined;
    pasteHint.value = "";
    void nextTick(() =>
      transcript.value?.scrollTo({
        top: transcript.value.scrollHeight,
        behavior: "smooth",
      }),
    );
  }
}
async function acceptFiles(files: FileList | File[]): Promise<void> {
  const file = files[0];
  if (!file) return;
  if (file.size > 5 * 1024 * 1024) {
    pasteHint.value = "Tệp quá lớn (tối đa 5 MB)";
    return;
  }
  const contentBase64 = await new Promise<string | undefined>((resolve) => {
    const reader = new FileReader();
    reader.onload = () =>
      resolve(
        typeof reader.result === "string"
          ? reader.result.split(",")[1]
          : undefined,
      );
    reader.onerror = () => resolve(undefined);
    reader.readAsDataURL(file);
  });
  attachment.value = {
    name: file.name,
    type: file.type || "application/octet-stream",
    size: file.size,
    contentBase64,
  };
  pasteHint.value = `Đã đính kèm ${file.name}`;
}
function onPaste(event: ClipboardEvent): void {
  const files = Array.from(event.clipboardData?.files ?? []);
  if (files.length) {
    event.preventDefault();
    void acceptFiles(files);
  }
}
function openWeb(): void {
  const value = webUrl.value.trim();
  if (!value) return;
  const normalized = /^https?:\/\//i.test(value) ? value : `https://${value}`;
  try {
    const parsed = new URL(normalized);
    const youtubeId = parsed.hostname.includes("youtube.com")
      ? parsed.searchParams.get("v")
      : parsed.hostname === "youtu.be"
        ? parsed.pathname.slice(1)
        : null;
    webFrameUrl.value = youtubeId
      ? `https://www.youtube.com/embed/${youtubeId}`
      : normalized;
  } catch {
    webFrameUrl.value = normalized;
  }
  webOpen.value = true;
  activateAstraSkill("browser");
}
async function openRequestedMedia(text: string): Promise<boolean> {
  if (!/(mở|bật|phát|nghe).*(nhạc|youtube)|(?:nhạc|youtube).*(mở|bật|phát|nghe)/i.test(text)) return false;
  const query = text.replace(/mở|bật|phát|nghe|giúp|cho|tôi|mình|nhạc|youtube|trên|đi|với/giu, " ").replace(/\s+/g, " ").trim() || "nhạc Việt Nam";
  const search = `https://www.youtube.com/results?search_query=${encodeURIComponent(query)}`;
  webUrl.value = search;
  try {
    const media = await client.resolveYouTube(query);
    webFrameUrl.value = media.embedUrl;
  } catch {
    webFrameUrl.value = search;
  }
  webOpen.value = true;
  activateAstraSkill("browser");
  return true;
}
function resize(event: MouseEvent): void {
  if (resizing.value === "left")
    leftWidth.value = Math.min(450, Math.max(230, event.clientX));
  if (resizing.value === "right")
    rightWidth.value = Math.min(
      620,
      Math.max(300, window.innerWidth - event.clientX),
    );
}
function endResize(): void {
  resizing.value = null;
  window.removeEventListener("mousemove", resize);
  window.removeEventListener("mouseup", endResize);
}
function beginResize(side: "left" | "right", event: MouseEvent): void {
  resizing.value = side;
  event.preventDefault();
  window.addEventListener("mousemove", resize);
  window.addEventListener("mouseup", endResize);
}
const timer = window.setInterval(() => {
  now.value = new Date();
}, 1000);
const refreshTimer = window.setInterval(() => {
  void live.refresh().catch(() => undefined);
  void refreshCockpitData();
}, 5000);
onMounted(() => {
  void refreshInterview().catch(() => undefined);
  void refreshCockpitData();
  void loadScopeOptions();
  void refreshCockpitLoop();
  document
    .getElementById("astra-command")
    ?.addEventListener("paste", onPaste as EventListener);
});
onBeforeUnmount(() => {
  window.clearInterval(timer);
  window.clearInterval(refreshTimer);
  endResize();
  document
    .getElementById("astra-command")
    ?.removeEventListener("paste", onPaste as EventListener);
});

function refreshCockpitLoop(): Promise<void> {
  return Promise.all([live.refresh(), refreshCockpitData()]).then(
    () => undefined,
  );
}
</script>

<template>
  <div class="command-deck">
    <header class="topbar">
      <div class="brand">
        <span class="brand-mark">A</span><strong>AGGROW</strong
        ><span>/ ASTRA WORKSPACE</span>
      </div>
      <h1>ASTRA COMMAND DECK</h1>
      <div class="system-meta">
        <span class="online">● Hệ thống ổn định</span
        ><time>{{ clockText }}</time
        ><span>vi-VN</span
        ><button class="setup-trigger" type="button" aria-label="Mở Setup Center" @click="setupOpen = true">⚙</button>
      </div>
    </header>
    <div class="deck-grid" :style="shellStyle" :class="{ resizing }">
      <div class="attachment-dock">
        <button type="button" @click="attachmentInput?.click()">
          📎
          {{ attachment ? attachment.name : "Đính kèm ảnh / tài liệu" }}</button
        ><input
          ref="attachmentInput"
          type="file"
          accept="image/*,.pdf,.doc,.docx,.xls,.xlsx,.txt,.md"
          hidden
          @change="
            ($event) =>
              acceptFiles(($event.target as HTMLInputElement).files ?? [])
          "
        /><span v-if="pasteHint">{{ pasteHint }}</span>
        <div v-if="sending" class="assistant-loading" role="status">
          <i></i><span>{{ activeWork?.phase || 'Astra đang làm việc' }}</span><b>{{ activeWork ? `${activeWork.progress}%` : '•••' }}</b><small v-if="activeWork">{{ activeWork.title }}</small>
        </div>
      </div>
      <aside class="left-rail">
        <section class="panel scope-panel">
          <div class="panel-title">
            <span>SCOPE SELECTOR</span><span v-if="scopeLoading">SYNC…</span>
          </div>
          <div class="scope-summary">
            <span>Workspace</span
            ><strong>{{
              workspaceOptions.find((item) => item.id === scope.workspaceId)
                ?.name || "Astra Workspace"
            }}</strong
            ><span>Project</span><strong>{{ projectName }}</strong
            ><button
              type="button"
              class="scope-open"
              @click="scopeDialogOpen = true"
            >
              Đổi Workspace / Project
            </button>
          </div>
          <small class="muted"
            >Đổi scope sẽ tải lại task, chat, wiki và interview.</small
          >
        </section>
        <section class="panel">
          <div class="panel-title"><span>WORKSPACE</span><span>LIVE</span></div>
          <p class="section-label">PROJECT SCOPE</p>
          <h2>{{ projectName }}</h2>
          <p class="muted">Workspace: {{ scope.workspaceId }}</p>
          <div class="project-tree">
            <strong>Task runtime</strong
            ><template v-for="task in cockpitTasks" :key="task.id"
              ><span>{{ label(task) }}</span
              ><small>{{ task.state }}</small></template
            ><span v-if="!cockpitTasks.length">Chưa có task runtime.</span>
          </div>
        </section>
        <section class="panel">
          <div class="panel-title">
            <span>TASK PIPELINE</span><b>{{ progress.total }}</b>
          </div>
          <div v-for="task in cockpitTasks" :key="task.id" class="task-row">
            <div>
              <strong>{{ label(task) }}</strong
              ><span>{{ task.progress }}%</span>
            </div>
            <i><b :style="{ width: `${task.progress}%` }"></b></i
            ><small>{{ task.state }}</small>
          </div>
          <p v-if="!cockpitTasks.length" class="empty-state">
            Chưa có dữ liệu task trong scope.
          </p>
        </section>
        <section class="panel telemetry">
          <div class="panel-title">
            <span>PROGRESS TELEMETRY</span><span>{{ progress.percent }}%</span>
          </div>
          <div class="donut">
            <strong>{{ progress.percent }}%</strong><small>task hoàn tất</small>
          </div>
          <ul>
            <li>
              Hoàn tất <b>{{ percent(progress.completed, progress.total) }}%</b>
            </li>
            <li>
              Đang chạy <b>{{ percent(progress.active, progress.total) }}%</b>
            </li>
            <li>
              Chờ xử lý <b>{{ percent(progress.queued, progress.total) }}%</b>
            </li>
            <li>
              Cần chú ý <b>{{ progress.attention }}</b>
            </li>
          </ul>
        </section>
      </aside>
      <button
        class="splitter"
        :class="{ active: resizing === 'left' }"
        type="button"
        aria-label="Thay đổi kích thước cột trái"
        @mousedown="beginResize('left', $event)"
        @keydown.left.prevent="leftWidth = Math.max(230, leftWidth - 16)"
        @keydown.right.prevent="leftWidth = Math.min(450, leftWidth + 16)"
      >
        <span></span>
      </button>
      <main class="center-stage">
        <section class="panel brain-panel" :class="{ 'brain-panel--hidden': centerTab !== 'chat' }">
          <div class="panel-title">
            <span>BRAIN CORE · LIVE</span><span class="online">● Sẵn sàng</span>
          </div>
          <div class="brain-scene">
            <AstraBrainCore />
            <div class="core-stats">
              <p class="section-label">CORE STATUS</p>
              <span
                >Live tasks <b>{{ progress.total }}</b></span
              ><span
                >Wiki docs <b>{{ wikiDocuments.length }}</b></span
              ><span
                >Provider
                <b>{{ activeProvider?.label || "Chưa có dữ liệu" }}</b></span
              ><span
                >Astra level <b>{{ evolutionProfile?.level ?? "—" }}</b></span
              >
            </div>
            <div class="task-orbit">
              <p class="section-label">TASK ORBIT</p>
              <span
                >Đang chạy <b>{{ progress.active }}</b></span
              ><span
                >Chờ xử lý <b>{{ progress.queued }}</b></span
              ><span
                >Cần chú ý <b>{{ progress.attention }}</b></span
              ><span
                >Hoàn tất <b>{{ progress.completed }}</b></span
              >
            </div>
          </div>
        </section>
        <section class="center-tab-panel panel">
          <nav class="center-tab-header" aria-label="Chức năng Astra">
            <button
              type="button"
              :class="{ active: centerTab === 'chat' }"
              @click="centerTab = 'chat'"
            >
              Hội thoại</button
            ><button
              type="button"
              :class="{ active: centerTab === 'workflow' }"
              @click="centerTab = 'workflow'"
            >
              Workflow</button
            ><button
              type="button"
              :class="{ active: centerTab === 'approve' }"
              @click="centerTab = 'approve'"
            >
              Approve & Enhance</button
            ><button
              type="button"
              :class="{ active: centerTab === 'enhance' }"
              @click="centerTab = 'enhance'"
            >
              Enhance Actions
            </button
            ><button type="button" :class="{ active: centerTab === 'research' }" @click="centerTab = 'research'">Research</button
            ><button type="button" class="documents-trigger" @click="openDocumentCenter">
              Tài liệu · {{ wikiDocuments.length }}
            </button>
          </nav>
          <div class="center-tab-body">
            <section v-if="centerTab === 'chat'" class="conversation">
              <div class="panel-title">
                <span>ASTRA CONVERSATION</span
                ><span v-if="sending">Đang xử lý…</span>
                <button class="history-toggle" type="button" @click="historyOpen = !historyOpen">
                  Lịch sử · {{ conversationTopics.length }}
                </button>
              </div>
              <aside v-if="historyOpen" class="history-drawer" aria-label="Lịch sử hội thoại">
                <header><strong>TOPIC THEO PROJECT</strong><button type="button" @click="historyOpen = false">×</button></header>
                <form @submit.prevent="refreshConversationTopics">
                  <input v-model="historyQuery" aria-label="Tìm lịch sử" placeholder="Tìm theo chủ đề…" />
                  <button type="submit">Tìm</button>
                </form>
                <p v-if="historyLoading" class="empty-state">Đang tải lịch sử…</p>
                <div v-for="topic in conversationTopics" :key="topic.id" class="history-topic" :class="{ active: conversationId === topic.id }">
                  <button class="history-open" type="button" @click="openConversation(topic)"><span><strong>{{ topic.title }}</strong><small>{{ new Date(topic.updatedAt).toLocaleString('vi-VN') }}</small></span></button>
                  <button class="history-action" type="button" aria-label="Đổi tên cuộc hội thoại" @click="renameConversation(topic)">✎</button>
                  <button class="history-action" type="button" aria-label="Lưu trữ cuộc hội thoại" @click="archiveConversation(topic)">⌁</button>
                </div>
                <p v-if="!historyLoading && !conversationTopics.length" class="empty-state">Chưa có chủ đề trong project này.</p>
              </aside>
              <div
                ref="transcript"
                class="conversation-scroll"
                aria-live="polite"
              >
                <article
                  v-for="(message, index) in messages"
                  :key="index"
                  :class="{ mine: message.from === 'Bạn' }"
                >
                  <span class="avatar">{{
                    message.from === "Bạn" ? "B" : "A"
                  }}</span>
                  <div>
                    <header>
                      <strong>{{ message.from }}</strong
                      ><time>{{ message.time }}</time>
                    </header>
                    <p>{{ message.text }}</p>
                  </div>
                </article>
              </div>
            </section>
            <AstraWorkflowCanvas
              v-else-if="centerTab === 'workflow'"
              :tasks="cockpitTasks"
              :loading="live.loading.value"
              :error="live.error.value"
            /><AstraResearchTimeline v-else-if="centerTab === 'research'" :scope="scope" /><AstraApproveEnhancePanel
              v-else-if="centerTab === 'approve'"
              :permissionTasks="permissionRequiredTasks"
              :blockedTasks="
                blockedTasks.filter(
                  (item) => !permissionRequiredTasks.includes(item),
                )
              "
              :approvals="approvals"
              :loadingApprovals="approvalsLoading"
              :approvalError="approvalError"
              :submittingApprovalId="approvalSubmittingId"
              @openPermission="openPermissionByTaskId"
              @retryTask="retryByTaskId"
              @decideCodexTask="decideCodexByTaskId($event[0], $event[1])"
              @decideApproval="decideApprovalById"
            />
            <section v-else class="action-center">
              <div v-if="blockedTasks.length === 0" class="empty-state">
                Hiện không có task cần hành động.
              </div>
              <div v-for="task in blockedTasks" :key="task.id" class="task-row">
                <div>
                  <strong>{{ label(task) }}</strong
                  ><small>{{ actionReason(task) }}</small>
                </div>
                <div class="task-actions">
                  <button type="button" @click="openPermissionModal(task)">
                    Approve</button
                  ><button type="button" @click="retryTask(task)">Retry</button>
                </div>
              </div>
            </section>
          </div>
          <form
            v-if="centerTab === 'chat'"
            class="command-composer"
            @submit.prevent="send"
          >
            <label for="astra-command">NHẮN CHO ASTRA</label
            ><textarea
              id="astra-command"
              v-model="draft"
              rows="2"
              placeholder="Nhập yêu cầu của bạn…"
              :disabled="sending"
              @keydown.enter.exact.prevent="send"
            ></textarea>
            <div class="composer-tools">
              <AstraVoiceOrb
                compact
                @click="activateAstraSkill('voice')"
                @transcript="draft = $event"
                @status="micStatus = $event"
              /><select v-model="selectedModel" aria-label="Mô hình">
                <option value="astra">AGY / Astra</option>
                <option value="code">Codex</option></select
              ><button
                class="send-command"
                type="submit"
                :disabled="!draft.trim() || sending"
              >
                Gửi
              </button>
            </div>
          </form>
        </section>
      </main>
      <button
        class="splitter"
        :class="{ active: resizing === 'right' }"
        type="button"
        aria-label="Thay đổi kích thước cột phải"
        @mousedown="beginResize('right', $event)"
        @keydown.left.prevent="rightWidth = Math.min(620, rightWidth + 16)"
        @keydown.right.prevent="rightWidth = Math.max(300, rightWidth - 16)"
      >
        <span></span>
      </button>
      <aside class="right-rail">
        <section class="panel model-panel">
          <div class="panel-title">
            <span>MODEL & MIC</span
            ><span class="status-chip">● {{ readinessText }}</span>
          </div>
          <div class="model-matrix">
            <span>Brain model</span
            ><b>{{ activeProvider?.label || "AGY / Astra" }}</b
            ><span>Code authority</span><b>Codex Review</b><span>Voice</span
            ><b>vi-VN Voice</b><span>Mic input</span><b>{{ micStatus }}</b>
          </div>
          <div class="readiness">
            <strong>{{ evolutionProfile?.level ?? "—" }}</strong
            ><span>Model readiness</span>
          </div>
        </section>
        <div class="right-pair">
          <section class="panel">
            <div class="panel-title">
              <span>ACTIVE AGENTS</span
              ><b>{{ runtimeSummary?.activeWorkers ?? 0 }}</b>
            </div>
            <div
              v-for="agent in activeAgents"
              :key="agent.name"
              class="agent-row"
            >
              <i :class="agent.tone"></i
              ><span
                ><strong>{{ agent.name }}</strong
                ><small>{{ agent.worker || agent.role }}</small></span
              ><b>CPU {{ agent.load }}%</b>
            </div>
          </section>
          <section class="panel codex-card">
            <div class="panel-title">
              <span>CODEX REVIEW</span><span>◇</span>
            </div>
            <strong>{{ codexScore }}/10</strong>
            <p>Codex Score</p>
            <span
              ><i>Logic</i><b>{{ codexScore }}</b></span
            ><span
              ><i>Accuracy</i><b>{{ codexScore }}</b></span
            ><span
              ><i>Clarity</i><b>{{ codexScore }}</b></span
            >
          </section>
        </div>
        <div class="right-pair">
          <section class="panel evidence-list">
            <div class="panel-title">
              <span>EVIDENCE</span><b>{{ wikiDocuments.length }}</b>
            </div>
            <p v-for="document in wikiDocuments.slice(0, 4)" :key="document.id">
              ▧ {{ document.title }}
            </p>
            <p v-if="!wikiDocuments.length">Chưa có tài liệu trong scope.</p>
          </section>
          <section class="panel live-logs">
            <div class="panel-title"><span>LIVE LOGS</span><em>● LIVE</em></div>
            <p v-for="task in cockpitTasks.slice(0, 4)" :key="task.id">
              {{ taskTime(task.createdAt) }} {{ label(task) }}
            </p>
            <p v-if="!cockpitTasks.length">Chưa có live event.</p>
          </section>
        </div>
        <section class="panel web-controller">
          <div class="panel-title">
            <span>WEB CONTROLLER</span
            ><button type="button" @click="webOpen = !webOpen">
              {{ webOpen ? "Ẩn" : "Mở" }}
            </button>
          </div>
          <div class="url-row">
            <input
              v-model="webUrl"
              type="url"
              aria-label="Web URL"
              placeholder="Nhập URL cần mở"
            /><button type="button" @click="openWeb">Mở</button>
          </div>
          <iframe
            v-if="webOpen"
            :src="webFrameUrl"
            title="Astra Web Controller"
            allow="autoplay; encrypted-media; picture-in-picture"
          ></iframe>
          <p v-else class="empty-state">Chưa mở phiên web.</p>
        </section>
      </aside>
    </div>
    <Teleport to="body"
      ><div
        v-if="scopeDialogOpen"
        class="scope-dialog-backdrop"
        @click.self="scopeDialogOpen = false"
      >
        <section
          class="scope-dialog"
          role="dialog"
          aria-modal="true"
          aria-labelledby="scope-dialog-title"
          tabindex="-1"
          @keydown.esc="scopeDialogOpen = false"
        >
          <header>
            <div>
              <p>ASTRA SCOPE CONTROL</p>
              <h2 id="scope-dialog-title">Workspace & Project</h2>
            </div>
            <button
              type="button"
              aria-label="Đóng chọn Workspace và Project"
              @click="scopeDialogOpen = false"
            >
              ×
            </button>
          </header>
          <div class="scope-dialog-grid">
            <section class="scope-dialog-section">
              <h3>Workspace Server</h3>
              <label for="workspace-select">Workspace</label
              ><select
                id="workspace-select"
                v-model="scope.workspaceId"
                :disabled="scopeLoading || !workspaceOptions.length"
                @change="selectWorkspace"
              >
                <option
                  v-if="!workspaceOptions.length"
                  :value="scope.workspaceId"
                >
                  Chưa có workspace từ server
                </option>
                <option
                  v-for="workspace in workspaceOptions"
                  :key="workspace.id"
                  :value="workspace.id"
                >
                  {{ workspace.name }}
                </option></select
              ><label for="project-select">Project</label
              ><select
                id="project-select"
                v-model="scope.projectId"
                :disabled="scopeLoading || !projectOptions.length"
                @change="selectProject"
              >
                <option v-if="!projectOptions.length" :value="scope.projectId">
                  {{ projectName }}
                </option>
                <option
                  v-for="project in projectOptions"
                  :key="project.id"
                  :value="project.id"
                >
                  {{ project.name }}
                </option></select
              ><small>Đồng bộ từ Brain API.</small>
            </section>
            <section class="scope-dialog-section local-scope">
              <h3>LOCAL WORKSPACE FOLDER</h3>
              <label for="local-root">Thư mục gốc</label>
              <div class="local-root-row">
                <input
                  id="local-root"
                  v-model="localRoot"
                  type="text"
                  spellcheck="false"
                  aria-label="Thư mục workspace local"
                /><button
                  type="button"
                  :disabled="localScanLoading || !localRoot.trim()"
                  @click="scanLocalProjects"
                >
                  {{ localScanLoading ? "Đang quét…" : "Quét project" }}
                </button>
              </div>
              <div class="folder-path">
                <i aria-hidden="true"></i><span>{{ localRoot }}</span>
                <b>{{ localProjects.length }} thư mục</b>
              </div>
              <div v-if="localScanLoading" class="folder-loading">
                <i></i><span>Đang đọc cấu trúc project…</span>
              </div>
              <div
                v-else-if="localProjects.length"
                class="folder-explorer"
                role="listbox"
                aria-label="Chọn project local"
              >
                <button
                  v-for="project in localProjects"
                  :key="project.id"
                  type="button"
                  class="folder-card"
                  :class="{ active: selectedLocalProjectId === project.id }"
                  role="option"
                  :aria-selected="selectedLocalProjectId === project.id"
                  @click="selectLocalProject(project)"
                >
                  <i class="folder-icon" aria-hidden="true"></i>
                  <span class="folder-copy"
                    ><strong>{{ project.name }}</strong
                    ><small>{{ project.localPath }}</small></span
                  >
                  <b class="folder-state">{{
                    selectedLocalProjectId === project.id ? "✓ Đang chọn" : "Mở"
                  }}</b>
                </button>
              </div>
              <div v-else class="folder-empty">
                <i class="folder-icon" aria-hidden="true"></i
                ><span
                  ><b>Chưa có project</b
                  ><small
                    >Nhấn “Quét project” để đọc các thư mục trong
                    workspace.</small
                  ></span
                >
              </div>
              <label for="local-project-select">Chọn project local</label
              ><select
                id="legacy-local-project-select"
                class="legacy-local-project-select"
                v-model="selectedLocalProjectId"
                :disabled="localScanLoading || !localProjects.length"
              >
                <option value="">Chưa chọn project</option>
                <option
                  v-for="project in localProjects"
                  :key="project.id"
                  :value="project.id"
                >
                  {{ project.name }} · {{ project.localPath }}
                </option></select
              ><small v-if="localScanMessage" class="local-status">{{
                localScanMessage
              }}</small
              ><small v-else
                >Project local sẽ dùng ngay làm scope runtime.</small
              >
            </section>
          </div>
          <footer>
            <div class="scope-current">
              <span>Scope hiện tại: <b>{{ projectName }}</b></span>
              <small v-if="selectedLocalProject">
                {{ selectedLocalProject.localPath }}
                <template v-if="activeProjectMetadata?.projectId"> · GUID {{ activeProjectMetadata.projectId }}</template>
                · slug {{ scope.projectId }}
              </small>
            </div>
            <button type="button" @click="scopeDialogOpen = false">
              Xong
            </button>
          </footer>
        </section>
      </div></Teleport
    ><FloatingCodexCharacter /><AstraInterviewModal
      v-if="interview"
      :session="interview"
      :submitting="interviewSubmitting"
      :error="interviewError"
      @answered="answerInterview"
    /><PermissionApprovalModal
      v-if="permissionRequest"
      :permission="permissionRequest.permission"
      :submitting="permissionSubmitting"
      :error="permissionError"
      @approve="approvePermission"
      @cancel="rejectPermission"
    /><AstraDocumentCenterModal
      v-if="documentCenterOpen"
      :documents="wikiDocuments"
      :selected="selectedDocument"
      :loading="documentLoading"
      :error="documentError"
      :project-name="projectName"
      @close="documentCenterOpen = false"
      @select="selectDocument"
      @retry="refreshCockpitData"
    /><AstraSetupModal
      v-if="setupOpen"
      :providers="providers"
      :testing-provider="testingProvider"
      :saving-provider="savingProvider"
      :mic-status="micStatus"
      :project-name="projectName"
      :browser-ready="webOpen"
      @close="setupOpen = false"
      @test-provider="testSetupProvider"
      @configure-provider="configureSetupProvider"
      @request-approval="requestSetupApproval"
    />
  </div>
</template>

<style scoped>
.command-deck {
  min-height: 100dvh;
  background:
    radial-gradient(circle at 48% 0%, #172554, transparent 38%), #050816;
  color: #e5eefc;
  font:
    14px Inter,
    system-ui,
    sans-serif;
}
.topbar {
  height: 54px;
  display: flex;
  align-items: center;
  gap: 24px;
  padding: 0 20px;
  border-bottom: 1px solid #1e3359;
  background: #081123;
}
.brand,
.system-meta {
  display: flex;
  align-items: center;
  gap: 10px;
  color: #8ba2c3;
  font:
    600 12px ui-monospace,
    monospace;
}
.brand strong {
  color: #e5eefc;
}
.brand-mark {
  display: grid;
  place-items: center;
  width: 24px;
  height: 24px;
  border: 1px solid #22d3ee;
  border-radius: 6px;
  color: #22d3ee;
}
.topbar h1 {
  margin: auto;
  color: #67e8f9;
  font:
    700 13px ui-monospace,
    monospace;
  letter-spacing: 0.12em;
}
.system-meta {
  margin-left: auto;
}
.setup-trigger {
  display: grid;
  place-items: center;
  width: 30px;
  height: 30px;
  border: 1px solid #29436d;
  border-radius: 8px;
  background: #0d1a32;
  color: #67e8f9;
  cursor: pointer;
}
.online {
  color: #34d399;
}
.deck-grid {
  display: grid;
  grid-template-columns: 280px minmax(520px, 1fr) 360px;
  gap: 10px;
  height: calc(100dvh - 54px);
  padding: 10px;
  overflow: auto;
}
.left-rail,
.right-rail,
.center-stage {
  display: grid;
  align-content: start;
  gap: 10px;
  min-width: 0;
}
.center-stage {
  grid-template-rows: minmax(340px, 48%) minmax(180px, 1fr) auto;
}
.panel {
  border: 1px solid #1e3359;
  border-radius: 8px;
  background: rgba(12, 25, 48, 0.88);
  box-shadow: inset 0 1px #123b5c;
  overflow: hidden;
}
.panel-title {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 11px 13px;
  border-bottom: 1px solid #1e3359;
  color: #67e8f9;
  font:
    700 11px ui-monospace,
    monospace;
  letter-spacing: 0.08em;
}
.section-label {
  margin: 14px 13px 5px;
  color: #67e8f9;
  font:
    700 10px ui-monospace,
    monospace;
}
.panel h2 {
  margin: 0 13px 6px;
}
.muted,
.empty-state {
  padding: 0 13px;
  color: #7f95b5;
  font-size: 12px;
}
.project-tree {
  display: grid;
  gap: 6px;
  padding: 12px 13px;
  border-top: 1px solid #1e3359;
  font-size: 12px;
}
.project-tree strong {
  color: #d7e7ff;
}
.project-tree small {
  padding-left: 12px;
  color: #7f95b5;
}
.task-row {
  display: grid;
  gap: 6px;
  padding: 11px 13px;
  border-bottom: 1px solid #1e3359;
}
.task-row div {
  display: flex;
  justify-content: space-between;
  font-size: 12px;
}
.task-row i {
  height: 3px;
  background: #1e3359;
}
.task-row i b {
  display: block;
  height: 100%;
  background: #22d3ee;
}
.task-row small {
  color: #7f95b5;
  font:
    10px ui-monospace,
    monospace;
  text-align: right;
}
.telemetry {
  display: grid;
  grid-template-columns: 100px 1fr;
}
.telemetry .panel-title {
  grid-column: 1/-1;
}
.donut {
  display: grid;
  place-content: center;
  justify-items: center;
  width: 78px;
  height: 78px;
  margin: 16px;
  border-radius: 50%;
  background:
    radial-gradient(circle, #0c1930 56%, transparent 58%),
    conic-gradient(#34d399 0 0%, #1e3359 0 100%);
}
.donut strong {
  font:
    700 18px ui-monospace,
    monospace;
}
.donut small {
  color: #7f95b5;
  font-size: 9px;
}
.telemetry ul {
  display: grid;
  align-content: center;
  gap: 8px;
  padding: 10px;
  margin: 0;
  list-style: none;
  color: #9eb2ce;
  font-size: 11px;
}
.telemetry li {
  display: flex;
  justify-content: space-between;
}
.telemetry b,
.core-stats b,
.task-orbit b {
  color: #67e8f9;
}
.brain-panel {
  min-height: 0;
}
.brain-panel--hidden {
  display: none;
}
.brain-scene {
  position: relative;
  height: calc(100% - 40px);
  min-height: 300px;
  background: radial-gradient(
    circle at center,
    #101c49,
    #050816 62%,
    transparent
  );
}
.core-stats,
.task-orbit {
  position: absolute;
  top: 12%;
  display: grid;
  width: 145px;
  padding: 10px;
  border: 1px solid #1e3359;
  border-radius: 6px;
  background: rgba(5, 8, 22, 0.75);
  font:
    10px ui-monospace,
    monospace;
}
.core-stats {
  left: 12px;
}
.task-orbit {
  right: 12px;
}
.core-stats .section-label,
.task-orbit .section-label {
  margin: 0 0 7px;
}
.core-stats span,
.task-orbit span {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  padding: 6px 0;
  border-bottom: 1px solid #1e3359;
  color: #9eb2ce;
}
.conversation {
  display: flex;
  flex-direction: column;
  min-height: 0;
}
.conversation-scroll {
  display: grid;
  align-content: start;
  gap: 10px;
  padding: 12px;
  overflow: auto;
}
.conversation article {
  display: flex;
  gap: 9px;
}
.conversation article.mine {
  flex-direction: row-reverse;
  text-align: right;
}
.conversation article > div {
  flex: 1;
  padding: 9px;
  border: 1px solid #1e3359;
  border-radius: 7px;
  background: #081123;
}
.conversation header {
  display: flex;
  gap: 9px;
}
.conversation time {
  color: #647b9c;
  font:
    10px ui-monospace,
    monospace;
}
.conversation p {
  margin: 6px 0 0;
  color: #b5c7df;
  font-size: 13px;
  line-height: 1.5;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  word-break: break-word;
}
.avatar {
  display: grid;
  place-items: center;
  flex: none;
  width: 28px;
  height: 28px;
  border: 1px solid #8b5cf6;
  border-radius: 50%;
  color: #c4b5fd;
  font:
    11px ui-monospace,
    monospace;
}
.command-composer {
  padding: 12px;
  border-color: #8b5cf6;
}
.command-composer label {
  display: block;
  margin-bottom: 7px;
  color: #67e8f9;
  font:
    700 10px ui-monospace,
    monospace;
}
.command-composer textarea {
  width: 100%;
  box-sizing: border-box;
  padding: 10px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #050816;
  color: #e5eefc;
  resize: none;
}
.composer-tools {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 8px;
}
.composer-tools select,
.send-command,
.url-row button {
  height: 34px;
  padding: 0 10px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #101d38;
  color: #e5eefc;
}
.send-command {
  border-color: #8b5cf6;
  background: #6d28d9;
}
.model-panel {
  position: relative;
  padding-bottom: 10px;
}
.model-matrix {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 9px;
  padding: 12px 95px 10px 13px;
  font-size: 11px;
}
.model-matrix span {
  color: #8ba2c3;
}
.model-matrix b {
  text-align: right;
}
.status-chip {
  color: #34d399;
  font:
    10px ui-monospace,
    monospace;
}
.readiness {
  position: absolute;
  right: 13px;
  top: 57px;
  display: grid;
  place-content: center;
  width: 64px;
  height: 64px;
  border: 5px solid #22d3ee;
  border-left-color: #8b5cf6;
  border-radius: 50%;
  text-align: center;
}
.readiness strong {
  font:
    16px ui-monospace,
    monospace;
}
.readiness span {
  color: #7f95b5;
  font-size: 9px;
}
.agent-row {
  display: grid;
  grid-template-columns: auto 1fr auto;
  gap: 8px;
  align-items: center;
  padding: 10px 12px;
  border-bottom: 1px solid #1e3359;
  font-size: 11px;
}
.agent-row i {
  width: 7px;
  height: 7px;
  border-radius: 50%;
}
.agent-row span {
  display: grid;
}
.agent-row small {
  color: #7f95b5;
}
.agent-row > b {
  color: #8ba2c3;
  font:
    10px ui-monospace,
    monospace;
}
.success {
  background: #34d399;
}
.cyan {
  background: #22d3ee;
}
.warning {
  background: #f59e0b;
}
.evidence-list p,
.live-logs p {
  margin: 0;
  padding: 8px 12px;
  border-bottom: 1px solid #1e3359;
  color: #9eb2ce;
  font-size: 11px;
}
.live-logs em {
  color: #34d399;
  font-style: normal;
}
.url-row {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 6px;
  padding: 10px;
}
.url-row input {
  min-width: 0;
  padding: 8px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #050816;
  color: #e5eefc;
}
.web-controller iframe {
  display: block;
  width: calc(100% - 20px);
  height: 180px;
  margin: 0 10px 10px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #050816;
}
@media (max-width: 1200px) {
  .deck-grid {
    grid-template-columns: 250px minmax(0, 1fr);
  }
  .right-rail {
    grid-column: 1/-1;
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
@media (max-width: 760px) {
  .topbar h1,
  .system-meta time {
    display: none;
  }
  .deck-grid {
    display: flex;
    flex-direction: column;
    height: auto;
  }
  .right-rail {
    display: grid;
    grid-template-columns: 1fr;
  }
  .center-stage {
    display: grid;
    grid-template-rows: 330px auto auto;
  }
  .core-stats {
    display: none;
  }
}
.scope-panel {
  display: grid;
  gap: 7px;
  padding-bottom: 12px;
}
.scope-summary {
  display: grid;
  grid-template-columns: 82px 1fr;
  gap: 7px;
  padding: 12px 13px 3px;
  font-size: 11px;
}
.scope-summary span {
  color: #8ba2c3;
}
.scope-summary strong {
  min-width: 0;
  overflow: hidden;
  color: #e5eefc;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.scope-open {
  grid-column: 1/-1;
  margin-top: 5px;
  height: 34px;
  border: 1px solid #0891b2;
  border-radius: 6px;
  background: linear-gradient(90deg, #0e3a55, #172554);
  color: #a5f3fc;
  font:
    700 11px ui-monospace,
    monospace;
  cursor: pointer;
}
.scope-panel .muted {
  margin: 2px 0 0;
}
.local-scope {
  display: grid;
  gap: 7px;
  margin: 5px 12px 0;
  padding: 11px;
  border: 1px solid #24466f;
  border-radius: 7px;
  background: linear-gradient(
    135deg,
    rgba(14, 37, 66, 0.86),
    rgba(5, 8, 22, 0.7)
  );
}
.local-scope > label {
  color: #67e8f9;
  font:
    700 10px ui-monospace,
    monospace;
  letter-spacing: 0.06em;
}
.local-root-row {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: 6px;
}
.local-root-row input,
.local-root-row button {
  min-width: 0;
  height: 32px;
  box-sizing: border-box;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #050816;
  color: #e5eefc;
}
.local-root-row input {
  padding: 0 8px;
  font:
    11px ui-monospace,
    monospace;
}
.local-root-row button {
  padding: 0 9px;
  border-color: #0891b2;
  background: #0e3a55;
  color: #a5f3fc;
  cursor: pointer;
}
.local-root-row button:disabled {
  cursor: not-allowed;
  opacity: 0.55;
}
.scope-panel .local-scope select {
  margin: 0;
  width: 100%;
  min-width: 0;
}
.local-status {
  color: #9eb2ce;
  font-size: 10px;
  line-height: 1.35;
  overflow-wrap: anywhere;
}
.scope-dialog-backdrop {
  position: fixed;
  z-index: 300;
  inset: 0;
  display: grid;
  place-items: center;
  padding: 24px;
  background: rgba(1, 5, 16, 0.74);
  backdrop-filter: blur(8px);
}
.scope-dialog {
  width: min(800px, 100%);
  border: 1px solid #22d3ee;
  border-radius: 12px;
  background: linear-gradient(145deg, #102044, #050816 62%);
  box-shadow:
    0 20px 80px rgba(0, 0, 0, 0.7),
    0 0 40px rgba(34, 211, 238, 0.14);
  outline: none;
}
.scope-dialog header,
.scope-dialog footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 16px 20px;
  border-bottom: 1px solid #1e3359;
}
.scope-dialog header p {
  margin: 0;
  color: #67e8f9;
  font:
    700 10px ui-monospace,
    monospace;
  letter-spacing: 0.12em;
}
.scope-dialog h2 {
  margin: 5px 0 0;
  font-size: 20px;
}
.scope-dialog header button {
  width: 32px;
  height: 32px;
  border: 1px solid #1e3359;
  border-radius: 50%;
  background: #081123;
  color: #e5eefc;
  font-size: 20px;
  cursor: pointer;
}
.scope-dialog-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 14px;
  padding: 18px;
}
.scope-dialog-section {
  display: grid;
  align-content: start;
  gap: 8px;
  min-width: 0;
  padding: 14px;
  border: 1px solid #1e3359;
  border-radius: 8px;
  background: rgba(5, 8, 22, 0.52);
}
.scope-dialog-section h3 {
  margin: 0 0 4px;
  color: #67e8f9;
  font:
    700 11px ui-monospace,
    monospace;
  letter-spacing: 0.08em;
}
.scope-dialog-section label {
  color: #8ba2c3;
  font-size: 11px;
}
.scope-dialog-section select {
  width: 100%;
  min-width: 0;
  height: 34px;
  padding: 0 8px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #050816;
  color: #e5eefc;
}
.scope-dialog-section small {
  color: #8ba2c3;
  font-size: 10px;
  line-height: 1.4;
}
.scope-dialog .local-scope {
  margin: 0;
}
.scope-dialog footer {
  border-top: 1px solid #1e3359;
  border-bottom: 0;
  color: #8ba2c3;
  font-size: 11px;
}
.scope-dialog footer b {
  color: #67e8f9;
}
.scope-dialog footer button {
  height: 34px;
  padding: 0 16px;
  border: 1px solid #8b5cf6;
  border-radius: 6px;
  background: #5b21b6;
  color: #fff;
  cursor: pointer;
}
@media (max-width: 640px) {
  .scope-dialog-backdrop {
    padding: 12px;
  }
  .scope-dialog-grid {
    grid-template-columns: 1fr;
    padding: 12px;
  }
  .scope-dialog header,
  .scope-dialog footer {
    padding: 13px;
  }
  .scope-dialog footer {
    align-items: flex-start;
    gap: 10px;
  }
}
/* Fixed-height cockpit: chat owns the center, Brain Core becomes a compact right-corner widget. */
.command-deck {
  height: 100dvh;
  min-height: 0;
  overflow: hidden;
}
.deck-grid {
  height: calc(100dvh - 54px);
  min-height: 0;
  overflow: hidden;
}
.left-rail,
.right-rail {
  min-height: 0;
  overflow: auto;
}
.center-stage {
  position: relative;
  display: grid;
  grid-template-rows: minmax(0, 1fr) auto;
  min-height: 0;
  height: 100%;
  overflow: hidden;
}
.brain-panel {
  position: absolute;
  z-index: 3;
  top: 10px;
  right: 10px;
  width: 230px;
  height: 178px;
  min-height: 0;
  background: rgba(5, 8, 22, 0.94);
}
.brain-scene {
  height: calc(100% - 40px);
  min-height: 0;
}
.brain-scene :deep(.brain-lines-3d) {
  transform: scale(0.72);
  transform-origin: center;
}
.core-stats,
.task-orbit {
  display: none;
}
.conversation {
  min-height: 0;
  height: 100%;
  padding-right: 0;
}
.conversation-scroll {
  min-height: 0;
  padding-right: 252px;
}
.center-tab-panel {
  min-height: 0;
  display: grid;
  grid-template-rows: auto minmax(0, 1fr) auto;
}
.center-tab-header {
  position: relative;
  z-index: 5;
  display: flex;
  gap: 8px;
  padding: 8px;
  overflow-x: auto;
  border-bottom: 1px solid #1e3359;
  background: rgba(8, 17, 35, 0.97);
}
.center-tab-header button {
  background: #101d38;
  border: 1px solid #1e3359;
  color: #d8e6ff;
  border-radius: 6px;
  padding: 7px 12px;
  font:
    700 11px ui-monospace,
    monospace;
  cursor: pointer;
  white-space: nowrap;
}
.center-tab-header .documents-trigger { margin-left: auto; border-color: #155e75; color: #67e8f9; }
.center-tab-header button.active {
  background: #1e3a66;
  color: #67e8f9;
  border-color: #67e8f9;
}
.conversation { position: relative; }
.conversation > .panel-title { padding-right: 238px; }
.history-toggle {
  margin-left: auto;
  border: 1px solid #155e75;
  border-radius: 5px;
  background: rgba(8, 145, 178, 0.12);
  color: #67e8f9;
  font: 600 10px ui-monospace, monospace;
  cursor: pointer;
}
.history-drawer {
  position: absolute;
  z-index: 8;
  inset: 38px 8px 8px auto;
  display: grid;
  grid-template-rows: auto auto minmax(0, 1fr);
  align-content: start;
  gap: 9px;
  width: min(360px, calc(100% - 16px));
  padding: 12px;
  border: 1px solid #22d3ee;
  border-radius: 8px;
  background: rgba(5, 12, 28, 0.97);
  box-shadow: -16px 0 40px rgba(0, 0, 0, 0.38);
  overflow: auto;
}
.history-drawer header,.history-drawer form,.history-topic { display:flex; align-items:center; gap:6px; }
.history-drawer header { justify-content:space-between; color:#67e8f9; font:700 10px ui-monospace,monospace; }
.history-drawer header button,.history-drawer form button { border:1px solid #1e3359; background:#0c1d35; color:#dff8ff; border-radius:4px; cursor:pointer; }
.history-drawer form input { min-width:0; flex:1; border:1px solid #1e3359; border-radius:5px; background:#081123; color:#e5eefc; padding:8px; }
.history-topic { justify-content:space-between; width:100%; padding:5px; border:1px solid #1e3359; border-radius:6px; background:#081123; color:#dff8ff; text-align:left; }
.history-topic:hover,.history-topic.active { border-color:#22d3ee; background:#0c2540; }
.history-open { display:block; flex:1; min-width:0; padding:4px; border:0; background:transparent; color:inherit; text-align:left; cursor:pointer; }
.history-topic span { display:grid; min-width:0; gap:4px; }
.history-topic strong { overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.history-topic small { color:#7087a9; font-size:9px; }
.history-action { flex:0 0 auto; border:0; background:transparent; color:#67e8f9; padding:6px; cursor:pointer; }
.center-tab-body {
  min-height: 0;
  overflow: auto;
}
.command-composer {
  z-index: 4;
}
.web-controller iframe {
  height: 150px;
}
.task-actions {
  display: flex;
  gap: 8px;
  justify-content: flex-end;
  margin-top: 4px;
}
.task-actions button {
  height: 26px;
  padding: 0 10px;
  border: 1px solid #1e3359;
  border-radius: 6px;
  background: #101d38;
  color: #e5eefc;
}
.web-controller {
  position: relative;
  z-index: 90;
}
.deck-grid:has(.assistant-loading) :deep(.astra-brain-core) .brain-model {
  animation: cockpit-neural-thinking 1.8s ease-in-out infinite;
}
.deck-grid:has(.assistant-loading) :deep(.astra-brain-core) .brain-glow {
  animation: cockpit-thinking-glow 1.4s ease-in-out infinite;
}
.deck-grid:has(.assistant-loading) :deep(.character-stage) {
  background: radial-gradient(
    circle at 50% 38%,
    rgba(251, 191, 36, 0.22),
    rgba(73, 220, 255, 0.14) 38%,
    transparent 68%
  );
  filter: saturate(1.22);
}
.deck-grid:has(.assistant-loading) :deep(.character-stage)::after {
  content: "THINKING · AGY";
  position: absolute;
  top: 4px;
  left: 50%;
  transform: translateX(-50%);
  color: #fbbf24;
  font: 0.48rem var(--font-mono);
  letter-spacing: 0.16em;
  text-shadow: 0 0 10px rgba(251, 191, 36, 0.75);
  animation: cockpit-thinking-label 1s steps(2, end) infinite;
  pointer-events: none;
}
@keyframes cockpit-neural-thinking {
  0%,
  100% {
    filter: brightness(1);
  }
  50% {
    filter: brightness(1.3) saturate(1.25);
  }
}
@keyframes cockpit-thinking-glow {
  0%,
  100% {
    opacity: 0.7;
    transform: translate(-50%, -50%) scale(0.94);
  }
  50% {
    opacity: 1;
    transform: translate(-50%, -50%) scale(1.12);
  }
}
@keyframes cockpit-thinking-label {
  50% {
    opacity: 0.45;
  }
}
.attachment-dock {
  position: fixed;
  z-index: 95;
  left: 50%;
  bottom: 76px;
  display: flex;
  align-items: center;
  gap: 8px;
  transform: translateX(-50%);
  padding: 5px 8px;
  border: 1px solid #1e3359;
  border-radius: 18px;
  background: rgba(5, 8, 22, 0.9);
  font-size: 10px;
}
.attachment-dock button {
  height: 26px;
  padding: 0 9px;
  border: 1px solid #1e3359;
  border-radius: 14px;
  background: #101d38;
  color: #b5c7df;
  cursor: pointer;
}
.attachment-dock span {
  color: #67e8f9;
}
.assistant-loading {
  display: flex;
  align-items: center;
  gap: 7px;
  color: #67e8f9;
  font:
    10px ui-monospace,
    monospace;
}
.assistant-loading i {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #34d399;
  box-shadow: 0 0 10px #34d399;
  animation: pulse 0.9s ease-in-out infinite;
}
.assistant-loading b {
  letter-spacing: 3px;
  animation: blink 1.2s steps(3, end) infinite;
}
.assistant-loading small {
  max-width: 260px;
  overflow: hidden;
  color: #8ba2c3;
  font-size: 10px;
  text-overflow: ellipsis;
  white-space: nowrap;
}
@keyframes pulse {
  50% {
    opacity: 0.35;
    transform: scale(0.7);
  }
}
@keyframes blink {
  0%,
  100% {
    opacity: 0.25;
  }
  50% {
    opacity: 1;
  }
}
.action-error-panel {
  position: absolute;
  left: 10px;
  right: 10px;
  top: 10px;
  z-index: 96;
  display: flex;
  gap: 8px;
  align-items: center;
  flex-wrap: wrap;
  padding: 8px 11px;
  border: 1px solid #b91c1c;
  border-radius: 8px;
  background: rgba(127, 29, 29, 0.85);
  color: #fecaca;
  font:
    600 12px ui-monospace,
    monospace;
}
.splitter {
  position: relative;
  align-self: stretch;
  width: 8px;
  min-width: 8px;
  padding: 0;
  border: 0;
  border-radius: 6px;
  background: rgba(30, 51, 89, 0.42);
  cursor: col-resize;
  touch-action: none;
}
.splitter::before {
  content: "";
  position: absolute;
  inset: 0 -5px;
}
.splitter span {
  position: absolute;
  top: 50%;
  left: 2px;
  width: 4px;
  height: 54px;
  transform: translateY(-50%);
  border-radius: 4px;
  background: #1e3359;
  box-shadow: 0 0 0 1px rgba(103, 232, 249, 0.12);
}
.splitter:hover,
.splitter:focus-visible,
.splitter.active {
  outline: none;
  background: rgba(34, 211, 238, 0.18);
}
.splitter:hover span,
.splitter:focus-visible span,
.splitter.active span {
  background: #22d3ee;
  box-shadow: 0 0 12px rgba(34, 211, 238, 0.65);
}
.right-pair {
  display: grid;
  grid-template-columns: minmax(0, 1.08fr) minmax(0, 0.92fr);
  gap: 10px;
}
.violet {
  background: #8b5cf6;
}
.codex-card {
  padding-bottom: 8px;
}
.codex-card > strong {
  display: block;
  padding: 12px 12px 0;
  color: #22d3ee;
  font:
    700 20px ui-monospace,
    monospace;
}
.codex-card > p {
  margin: 2px 12px 8px;
  color: #8ba2c3;
  font-size: 10px;
}
.codex-card > span {
  display: flex;
  justify-content: space-between;
  padding: 5px 12px;
  color: #8ba2c3;
  font-size: 10px;
}
.codex-card i {
  font-style: normal;
}
.web-controller {
  min-height: 250px;
}
.web-controller > .empty-state {
  display: grid;
  place-content: center;
  height: 145px;
  margin: 0 10px 10px;
  border: 1px dashed #1e3359;
  border-radius: 6px;
  text-align: center;
}
.right-rail {
  padding-right: 2px;
}
@media (max-width: 1200px) {
  .splitter {
    display: none;
  }
  .deck-grid {
    grid-template-columns: 250px minmax(0, 1fr) !important;
  }
  .right-pair {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
@media (max-width: 760px) {
  .right-pair {
    grid-template-columns: 1fr;
  }
}
.scope-dialog {
  width: min(920px, 100%);
}
.scope-dialog-grid {
  grid-template-columns: minmax(250px, 0.8fr) minmax(420px, 1.2fr);
}
.scope-dialog-section [for="local-project-select"],
.legacy-local-project-select {
  display: none;
}
.folder-path {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  gap: 8px;
  align-items: center;
  min-height: 30px;
  padding: 0 9px;
  border: 1px solid #1e3359;
  border-radius: 5px;
  background: #081123;
  color: #8ba2c3;
  font:
    10px ui-monospace,
    monospace;
}
.folder-path i {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #22d3ee;
  box-shadow: 0 0 8px rgba(34, 211, 238, 0.65);
}
.folder-path span {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.folder-path b {
  color: #67e8f9;
  font-weight: 600;
}
.folder-explorer {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
  max-height: 280px;
  padding: 2px;
  overflow: auto;
}
.folder-card {
  display: grid;
  grid-template-columns: 38px minmax(0, 1fr) auto;
  gap: 10px;
  align-items: center;
  min-width: 0;
  min-height: 64px;
  padding: 10px;
  border: 1px solid #1e3359;
  border-radius: 7px;
  background: #081123;
  color: #e5eefc;
  text-align: left;
  cursor: pointer;
  transition:
    border-color 140ms ease,
    background-color 140ms ease,
    transform 140ms ease;
}
.folder-card:hover,
.folder-card:focus-visible {
  border-color: #0891b2;
  background: #0c1d35;
  outline: none;
  transform: translateY(-1px);
}
.folder-card.active {
  border-color: #67e8f9;
  background: linear-gradient(135deg, rgba(8, 145, 178, 0.34), rgba(14, 58, 85, 0.88));
  box-shadow: inset 4px 0 #22d3ee, 0 0 0 1px rgba(34, 211, 238, 0.22), 0 0 20px rgba(8, 145, 178, 0.2);
  transform: translateY(-1px);
}
.folder-card.active .folder-icon {
  border-color: #67e8f9;
  background: #0e7490;
  box-shadow: 0 0 14px rgba(34, 211, 238, 0.3);
}
.folder-card.active .folder-copy strong,
.folder-card.active .folder-state {
  color: #ecfeff;
}
.folder-icon {
  position: relative;
  display: block;
  width: 34px;
  height: 25px;
  margin-top: 4px;
  border: 1px solid #0891b2;
  border-radius: 4px;
  background: #0e3a55;
  box-shadow: inset 0 1px rgba(103, 232, 249, 0.18);
}
.folder-icon::before {
  content: "";
  position: absolute;
  top: -6px;
  left: 2px;
  width: 15px;
  height: 7px;
  border: 1px solid #0891b2;
  border-bottom: 0;
  border-radius: 4px 4px 0 0;
  background: #0e3a55;
}
.folder-copy {
  display: grid;
  min-width: 0;
  gap: 4px;
}
.folder-copy strong {
  overflow: hidden;
  color: #dff8ff;
  font:
    700 12px ui-monospace,
    monospace;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.folder-copy small {
  overflow: hidden;
  color: #7087a9;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.folder-state {
  color: #67e8f9;
  font:
    600 9px ui-monospace,
    monospace;
  white-space: nowrap;
}
.scope-current {
  display: grid;
  min-width: 0;
  gap: 4px;
}
.scope-current small {
  max-width: 700px;
  overflow: hidden;
  color: #8ba2c3;
  font: 10px ui-monospace, monospace;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.folder-empty,
.folder-loading {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 12px;
  min-height: 112px;
  border: 1px dashed #24466f;
  border-radius: 7px;
  background: rgba(8, 17, 35, 0.58);
  color: #8ba2c3;
}
.folder-empty span {
  display: grid;
  gap: 5px;
}
.folder-empty b {
  color: #dff8ff;
  font-size: 11px;
}
.folder-loading i {
  width: 14px;
  height: 14px;
  border: 2px solid #1e3359;
  border-top-color: #22d3ee;
  border-radius: 50%;
  animation: folder-spin 0.8s linear infinite;
}
@keyframes folder-spin {
  to {
    transform: rotate(360deg);
  }
}
@media (max-width: 700px) {
  .scope-dialog-grid,
  .folder-explorer {
    grid-template-columns: 1fr;
  }
  .folder-explorer {
    max-height: 230px;
  }
}
@media (prefers-reduced-motion: reduce) {
  .folder-card {
    transition: none;
  }
  .folder-loading i {
    animation: none;
  }
}
</style>
