import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { describe, expect, it } from "vitest";

const source = readFileSync(resolve(process.cwd(), "src/App.vue"), "utf8");

describe("Astra cockpit desktop layout", () => {
  it("renders two keyboard-accessible split handles", () => {
    expect(source.match(/class="splitter"/g)).toHaveLength(2);
    expect(source).toContain("beginResize('left', $event)");
    expect(source).toContain("beginResize('right', $event)");
  });

  it("keeps the approved right rail information architecture", () => {
    for (const title of [
      "MODEL & MIC",
      "ACTIVE AGENTS",
      "CODEX REVIEW",
      "EVIDENCE",
      "LIVE LOGS",
      "WEB CONTROLLER",
    ]) {
      expect(source).toContain(title);
    }
    expect(source).toContain("const activeProvider = computed")
    expect(source).toContain('selectedModel.value === "code" ? "codex-local" : "antigravity-cli"')
    expect(source).toContain('activeProvider?.label || "AGY / Astra"')
  });

  it("keeps the new functional tabs in the center workspace", () => {
    for (const tab of [
      "Hội thoại",
      "Workflow",
      "Approve & Enhance",
      "Enhance Actions",
    ]) {
      expect(source).toContain(tab);
    }
    expect(source).toContain("<AstraWorkflowCanvas");
    expect(source).toContain("<AstraApproveEnhancePanel");
    expect(source).toContain(':class="{ \'brain-panel--hidden\': centerTab !== \'chat\' }"');
    expect(source).toMatch(/\.brain-panel--hidden\s*\{[^}]*display:\s*none;/s);
    expect(source).toContain("Tài liệu · {{ wikiDocuments.length }}");
    expect(source).toMatch(/\.center-tab-header\s*\{[^}]*position:\s*relative;[^}]*z-index:\s*5;/s);
    expect(source).toMatch(
      /const centerTab = ref<["']chat["'] \| ["']workflow["'] \| ["']approve["'] \| ["']enhance["'] \| ["']research["']>\(["']chat["']\)/,
    );
  });

  it("keeps local workspace discovery and project mapping controls", () => {
    for (const text of [
      "LOCAL WORKSPACE FOLDER",
      "Quét project",
      "Chọn project local",
    ]) {
      expect(source).toContain(text);
    }
    expect(source).toMatch(/localRoot = ref\(["']D:\\\\Project\\\\AGGROW["']\)/);
    expect(source).toContain("client.listLocalProjects(localRoot.value)");
    expect(source).toContain('@click="scanLocalProjects"');
    expect(source).toContain('class="folder-explorer"');
    expect(source).toContain('class="folder-card"');
    expect(source).toContain('role="listbox"');
    expect(source).toContain('@click="selectLocalProject(project)"');
    expect(source).toContain('✓ Đang chọn');
    expect(source).toContain('activeProjectMetadata?.projectId');
    expect(source).toContain('Lịch sử · {{ conversationTopics.length }}');
    expect(source).toContain('openConversation(topic)');
    expect(source).toContain('openRequestedMedia(text)');
    expect(source).toContain('Đã mở nhạc ngay trong Web Controller.');
    expect(source).not.toContain('await fetch("http://localhost:5190/session/open"');
    expect(source).toContain('allow="autoplay; encrypted-media; picture-in-picture"');
    expect(source).toContain('knowledgeScope.value');
    expect(source).not.toContain('id="local-project-select"');
  });

  it("moves workspace and local project mapping into an accessible scope popup", () => {
    expect(source).toContain("const scopeDialogOpen = ref(false)");
    expect(source).toContain("Đổi Workspace / Project");
    expect(source).toContain('class="scope-dialog-backdrop"');
    expect(source).toContain('aria-modal="true"');
    expect(source).toContain('@click.self="scopeDialogOpen = false"');
  });
});
