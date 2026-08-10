<template>
  <CyberCard :title="embedded ? '正文创作' : 'STEP 5 — 逐章生成 & SKILL 演化'" class="content-viewer-card" :class="{ 'content-viewer-card--embedded': embedded }">
    <el-empty v-if="!store.currentProject" description="请先创建或选择一个小说项目。" />
    <el-alert
      v-else-if="!shortStoryMode && store.currentProject.status < 3 && !store.chapters.length"
      title="请先完成前序步骤（生成大纲、角色、目录）。"
      type="info"
      show-icon
      :closable="false"
    />
    <template v-else>
      <div v-if="shortStoryMode" class="short-story-meta">
        <span>短篇正文 · 上限 {{ maxWordLimit.toLocaleString() }} 字</span>
        <span v-if="currentWordCount">当前约 {{ currentWordCount.toLocaleString() }} 字</span>
      </div>
      <section class="chapter-toolbar" :class="{ 'chapter-toolbar--short': shortStoryMode }">
        <div v-if="!shortStoryMode" class="chapter-toolbar__head">
          <span class="chapter-toolbar__label">章节目录</span>
          <span class="chapter-toolbar__meta">
            共 {{ store.chapters.length }} 章 · 已生成 {{ generatedChapters.length }} 章
          </span>
        </div>

        <el-scrollbar v-if="!shortStoryMode" max-height="148" class="chapters-scroll" always>
          <el-radio-group v-model="selectedId" class="chapters-bar" @change="onChapterChange">
            <el-radio-button
              v-for="ch in store.chapters"
              :key="ch.id"
              :value="ch.id"
              :class="{ done: ch.status >= 1, current: ch.id === currentGenId }"
            >
              {{ ch.chapterNumber }}
            </el-radio-button>
          </el-radio-group>
        </el-scrollbar>

        <div v-if="!shortStoryMode" class="gen-controls">
          <CyberButton @click="generateSequential" :disabled="isGenerating || isPolishing || isTypoDetecting || isTypoApplying || isSensitiveChecking">
            {{ isGenerating ? `生成中 第${currentGenNum}/${store.chapters.length}章...` : '按顺序逐章生成' }}
          </CyberButton>
          <CyberButton v-if="selectedId && !isGenerating && !isPolishing && !isTypoDetecting && !isTypoApplying && !isSensitiveChecking" plain @click="generateSingle(selectedId)">
            生成本章
          </CyberButton>
          <CyberButton
            v-if="selectedId && !isGenerating && !isPolishing && !isTypoDetecting && !isTypoApplying && !isSensitiveChecking"
            plain
            @click="openSkillPanel"
          >
            章节 SKILL
          </CyberButton>
          <CyberButton
            v-if="selectedId && !isGenerating && !isPolishing && !isTypoDetecting && !isTypoApplying && !isSensitiveChecking"
            plain
            :disabled="genSkillLoading"
            @click="genChapterSkill"
          >
            {{ genSkillLoading ? 'SKILL 生成中...' : '生成/刷新 SKILL' }}
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isTypoDetecting && !isSensitiveChecking && !isConsistencyChecking"
            plain
            @click="openConsistencyDialog"
          >
            批量一致性检查
          </CyberButton>
          <CyberButton
            v-if="store.chapters.length && !isGenerating && !isPolishing && !isTypoDetecting && !isTypoApplying && !isSensitiveChecking"
            plain
            @click="openRegenDialog"
          >
            选章重生成
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isTypoDetecting && !isSensitiveChecking"
            plain
            @click="openPolishDialog"
          >
            章节润色/去 AI 味
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isTypoDetecting && !isSensitiveChecking"
            plain
            @click="openTypoDialog"
          >
            错别字识别
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isTypoDetecting && !isSensitiveChecking && !isSensitiveApplying"
            plain
            @click="openSensitiveDialog"
          >
            敏感词校验
          </CyberButton>
        </div>
        <div v-else class="gen-controls">
          <CyberButton @click="generateSingle(selectedId || store.chapters[0]?.id || '')" :disabled="isGenerating || !store.chapters.length || isPolishing">
            {{ isGenerating ? '生成中...' : '生成短篇正文' }}
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isSensitiveChecking && !isSensitiveApplying && !isConsistencyChecking"
            plain
            @click="openConsistencyDialog"
          >
            一致性检查
          </CyberButton>
          <CyberButton v-if="generatedChapters.length && !isGenerating && !isPolishing" plain @click="runShortStoryPolish">
            润色 / 去 AI 味
          </CyberButton>
          <CyberButton
            v-if="generatedChapters.length && !isGenerating && !isPolishing && !isSensitiveChecking && !isSensitiveApplying"
            plain
            @click="openSensitiveDialog"
          >
            敏感词校验
          </CyberButton>
        </div>
      </section>

      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="viewer-error-alert" />

      <el-form v-if="generatedChapters.length && !streamingText && !isGenerating" inline class="polish-options">
        <el-form-item v-if="!shortStoryMode" label="最少目标字数">
          <el-input-number v-model="minWordCount" :min="500" :step="500" />
        </el-form-item>
        <el-form-item v-else label="润色字数">
          <el-text size="small" type="info">
            按当前正文约 {{ currentWordCount.toLocaleString() }} 字润色，上限 {{ maxWordLimit.toLocaleString() }} 字
          </el-text>
        </el-form-item>
        <el-form-item label="润色要求" class="polish-field">
          <div class="polish-field-row">
            <el-input
              v-model="polishInstruction"
              type="textarea"
              :rows="3"
              placeholder="如更口语化、更强压迫感、减少解释性语句..."
            />
            <CyberButton plain class="polish-preset-btn" @click="applyEngagementPolishPreset">
              爽点强化润色
            </CyberButton>
          </div>
          <p v-if="audienceLabel" class="polish-preset-hint">
            预设按当前项目受众「{{ audienceLabel }}」生成，可在此基础上修改。
          </p>
        </el-form-item>
      </el-form>

      <el-scrollbar v-if="store.workflowLogs.length" max-height="280" class="cmd-panel matrix-panel">
        <div class="matrix-title">WRITER CONSOLE</div>
        <div v-for="(log, i) in store.workflowLogs.slice(-30)" :key="i" class="cmd-line" :class="log.level">
          <span class="cmd-time">[{{ log.at }}]</span> {{ log.text }}
        </div>
      </el-scrollbar>

      <el-dialog
        v-model="consistencyDialogVisible"
        title="选择要一致性检查的章节"
        width="620px"
        class="novel-dialog"
        destroy-on-close
        @closed="resetConsistencyDialog"
      >
        <p class="polish-dialog-hint">
          按章节顺序逐章检查世界观、角色与情节连续性，AI 交互与报告将输出到 WRITER CONSOLE。
        </p>
        <div class="polish-dialog-actions">
          <CyberButton plain @click="selectAllConsistencyChapters">全选</CyberButton>
          <CyberButton plain @click="clearConsistencySelection">取消全选</CyberButton>
          <span class="polish-dialog-count">已选 {{ consistencySelectedIds.length }} / {{ generatedChapters.length }} 章</span>
        </div>
        <el-checkbox-group v-model="consistencySelectedIds" class="polish-chapter-list">
          <el-checkbox
            v-for="ch in generatedChapters"
            :key="ch.id"
            :label="ch.id"
            class="polish-chapter-item"
            :disabled="isConsistencyChecking"
          >
            第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
          </el-checkbox>
        </el-checkbox-group>
        <div v-if="isConsistencyChecking" class="sensitive-check-live">
          <p class="sensitive-check-progress">{{ consistencyProgressLabel }}</p>
          <StreamConsole
            :visible="true"
            :text="consistencyAiStreamText"
            title="AI 交互"
            badge="一致性检查"
            :typewriter="true"
            :max-height="220"
            class-name="stream-box ai-interaction-console sensitive-stream"
          />
        </div>
        <template #footer>
          <CyberButton plain @click="consistencyDialogVisible = false">取消</CyberButton>
          <CyberButton :disabled="!consistencySelectedIds.length || isConsistencyChecking" @click="confirmBatchConsistency">
            {{ isConsistencyChecking ? '检查中...' : '开始检查' }}
          </CyberButton>
        </template>
      </el-dialog>

      <el-dialog
        v-model="polishDialogVisible"
        title="选择要润色的章节"
        width="560px"
        class="novel-dialog"
        destroy-on-close
      >
        <p class="polish-dialog-hint">仅显示已生成正文的章节，确认后将按章节顺序依次润色并输出一致性检查报告到 WRITER CONSOLE。</p>
        <div class="polish-dialog-actions">
          <CyberButton plain @click="selectAllPolishChapters">全选</CyberButton>
          <CyberButton plain @click="clearPolishSelection">取消全选</CyberButton>
          <span class="polish-dialog-count">已选 {{ polishSelectedIds.length }} / {{ generatedChapters.length }} 章</span>
        </div>
        <el-checkbox-group v-model="polishSelectedIds" class="polish-chapter-list">
          <el-checkbox
            v-for="ch in generatedChapters"
            :key="ch.id"
            :label="ch.id"
            class="polish-chapter-item"
          >
            第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
          </el-checkbox>
        </el-checkbox-group>
        <template #footer>
          <CyberButton plain @click="polishDialogVisible = false">取消</CyberButton>
          <CyberButton :disabled="!polishSelectedIds.length || isPolishing" @click="confirmBatchPolish">
            {{ isPolishing ? '润色中...' : '确认润色' }}
          </CyberButton>
        </template>
      </el-dialog>

      <el-dialog
        v-model="typoDialogVisible"
        :title="typoStep === 'select' ? '选择要识别错别字的章节' : '错别字识别结果'"
        width="720px"
        class="novel-dialog typo-dialog"
        destroy-on-close
        @closed="resetTypoDialog"
      >
        <template v-if="typoStep === 'select'">
          <p class="polish-dialog-hint">仅显示已生成正文的章节。识别完成后可逐条确认是否替换。</p>
          <div class="polish-dialog-actions">
            <CyberButton plain @click="selectAllTypoChapters">全选</CyberButton>
            <CyberButton plain @click="clearTypoSelection">取消全选</CyberButton>
            <span class="polish-dialog-count">已选 {{ typoSelectedIds.length }} / {{ generatedChapters.length }} 章</span>
          </div>
          <el-checkbox-group v-model="typoSelectedIds" class="polish-chapter-list">
            <el-checkbox
              v-for="ch in generatedChapters"
              :key="ch.id"
              :label="ch.id"
              class="polish-chapter-item"
            >
              第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
            </el-checkbox>
          </el-checkbox-group>
        </template>

        <template v-else>
          <div v-if="typoFlatItems.length" class="typo-review-toolbar">
            <CyberButton plain @click="selectAllTypoFixes">全部替换</CyberButton>
            <CyberButton plain @click="clearTypoFixes">全部跳过</CyberButton>
            <span class="polish-dialog-count">
              共 {{ typoFlatItems.length }} 处，已选替换 {{ typoAcceptedCount }} 处
            </span>
          </div>
          <el-empty v-if="!typoFlatItems.length && !isTypoDetecting" description="未识别到明显错别字" />
          <el-table v-else :data="typoFlatItems" size="small" stripe max-height="360" class="typo-table">
            <el-table-column label="章节" width="100">
              <template #default="{ row }">第{{ row.chapterNumber }}章</template>
            </el-table-column>
            <el-table-column prop="original" label="原文" min-width="90" show-overflow-tooltip />
            <el-table-column prop="suggestion" label="建议" min-width="90" show-overflow-tooltip />
            <el-table-column prop="reason" label="说明" min-width="120" show-overflow-tooltip />
            <el-table-column label="替换" width="72" align="center">
              <template #default="{ row }">
                <el-switch v-model="typoAcceptMap[row.key]" />
              </template>
            </el-table-column>
          </el-table>
        </template>

        <template #footer>
          <CyberButton plain @click="typoStep === 'review' ? (typoStep = 'select') : (typoDialogVisible = false)">
            {{ typoStep === 'review' ? '返回选章' : '取消' }}
          </CyberButton>
          <CyberButton
            v-if="typoStep === 'select'"
            :disabled="!typoSelectedIds.length || isTypoDetecting"
            @click="runTypoDetect"
          >
            {{ isTypoDetecting ? '识别中...' : '开始识别' }}
          </CyberButton>
          <CyberButton
            v-else
            :disabled="!typoAcceptedCount || isTypoApplying"
            @click="confirmTypoApply"
          >
            {{ isTypoApplying ? '替换中...' : `应用 ${typoAcceptedCount} 处替换` }}
          </CyberButton>
        </template>
      </el-dialog>

      <el-dialog
        v-model="sensitiveDialogVisible"
        :title="sensitiveStep === 'select' ? '选择要校验敏感词的章节' : '敏感词校验与 AI 替换'"
        width="760px"
        class="novel-dialog sensitive-dialog"
        destroy-on-close
        @closed="resetSensitiveDialog"
      >
        <template v-if="sensitiveStep === 'select'">
          <p class="polish-dialog-hint">
            扫描词库后由 AI 生成替换建议（如「毛泽东」→「教员」）。可在
            <code>config/sensitive-words.json</code> 的 <code>wordReplacements</code> 中维护预设。
          </p>
          <div class="polish-dialog-actions">
            <CyberButton plain @click="selectAllSensitiveChapters">全选</CyberButton>
            <CyberButton plain @click="clearSensitiveSelection">取消全选</CyberButton>
            <span class="polish-dialog-count">已选 {{ sensitiveSelectedIds.length }} / {{ generatedChapters.length }} 章</span>
          </div>
          <el-checkbox-group v-model="sensitiveSelectedIds" class="polish-chapter-list">
            <el-checkbox
              v-for="ch in generatedChapters"
              :key="ch.id"
              :label="ch.id"
              class="polish-chapter-item"
              :disabled="isSensitiveChecking"
            >
              第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
            </el-checkbox>
          </el-checkbox-group>
          <div v-if="isSensitiveChecking" class="sensitive-check-live">
            <p class="sensitive-check-progress">{{ sensitiveProgressLabel }}</p>
            <StreamConsole
              :visible="true"
              :text="sensitiveAiStreamText"
              title="AI 交互"
              :badge="sensitiveAiOperationLabel"
              :typewriter="true"
              :max-height="220"
              class-name="stream-box ai-interaction-console sensitive-stream"
            />
          </div>
        </template>

        <template v-else>
          <el-alert
            v-if="sensitiveResults"
            :type="sensitiveResults.totalHitCount ? 'warning' : 'success'"
            show-icon
            :closable="false"
            class="sensitive-summary"
            :title="sensitiveResults.totalHitCount
              ? `共 ${sensitiveResults.totalHitCount} 处敏感词，请确认 AI 替换后应用`
              : '未发现词库中的敏感词'"
          />
          <div v-if="sensitiveFlatItems.length" class="typo-review-toolbar">
            <CyberButton plain @click="selectAllSensitiveFixes">全部替换</CyberButton>
            <CyberButton plain @click="clearSensitiveFixes">全部跳过</CyberButton>
            <span class="polish-dialog-count">
              共 {{ sensitiveFlatItems.length }} 处，已选替换 {{ sensitiveAcceptedCount }} 处
            </span>
          </div>
          <el-empty v-if="!sensitiveFlatItems.length && !isSensitiveChecking" description="所选章节未命中词库条目" />
          <el-table v-else :data="sensitiveFlatItems" size="small" stripe max-height="380" class="sensitive-table">
            <el-table-column label="章节" width="88">
              <template #default="{ row }">第{{ row.chapterNumber }}章</template>
            </el-table-column>
            <el-table-column prop="word" label="敏感词" width="96" show-overflow-tooltip />
            <el-table-column label="标准词" width="88" show-overflow-tooltip>
              <template #default="{ row }">{{ row.canonicalWord && row.canonicalWord !== row.word ? row.canonicalWord : '—' }}</template>
            </el-table-column>
            <el-table-column label="建议替换" min-width="120">
              <template #default="{ row }">
                <el-input
                  v-model="sensitiveReplacementMap[row.key]"
                  size="small"
                  :disabled="isSensitiveApplying"
                />
              </template>
            </el-table-column>
            <el-table-column prop="replacementReason" label="说明" width="100" show-overflow-tooltip />
            <el-table-column prop="contextSnippet" label="上下文" min-width="180" show-overflow-tooltip />
            <el-table-column label="替换" width="72" align="center">
              <template #default="{ row }">
                <el-switch v-model="sensitiveAcceptMap[row.key]" :disabled="isSensitiveApplying" />
              </template>
            </el-table-column>
          </el-table>
        </template>

        <template #footer>
          <CyberButton plain @click="sensitiveStep === 'review' ? (sensitiveStep = 'select') : (sensitiveDialogVisible = false)">
            {{ sensitiveStep === 'review' ? '返回选章' : '取消' }}
          </CyberButton>
          <CyberButton
            v-if="sensitiveStep === 'select'"
            :disabled="!sensitiveSelectedIds.length || isSensitiveChecking"
            @click="runSensitiveCheck"
          >
            {{ isSensitiveChecking ? 'AI 分析中...' : '开始校验' }}
          </CyberButton>
          <CyberButton
            v-else
            :disabled="!sensitiveAcceptedCount || isSensitiveApplying"
            @click="confirmSensitiveApply"
          >
            {{ isSensitiveApplying ? '替换中...' : `应用 ${sensitiveAcceptedCount} 处替换` }}
          </CyberButton>
        </template>
      </el-dialog>

      <el-dialog
        v-model="regenDialogVisible"
        title="选章重新逐章生成"
        width="560px"
        class="novel-dialog"
        destroy-on-close
        @closed="resetRegenDialog"
      >
        <p class="polish-dialog-hint">
          按章节序号顺序依次重新生成正文，将覆盖所选章节已有内容。可选在每章生成前刷新该章章节 SKILL。
        </p>
        <el-form label-width="0" class="regen-options">
          <el-form-item>
            <el-checkbox v-model="regenRefreshSkillBefore">
              每章生成前刷新章节 SKILL（基于当前大纲与前文重新生成创作规范）
            </el-checkbox>
          </el-form-item>
        </el-form>
        <div class="polish-dialog-actions">
          <CyberButton plain @click="selectAllRegenChapters">全选</CyberButton>
          <CyberButton plain @click="clearRegenSelection">取消全选</CyberButton>
          <span class="polish-dialog-count">已选 {{ regenSelectedIds.length }} / {{ allChaptersSorted.length }} 章</span>
        </div>
        <el-checkbox-group v-model="regenSelectedIds" class="polish-chapter-list">
          <el-checkbox
            v-for="ch in allChaptersSorted"
            :key="ch.id"
            :label="ch.id"
            class="polish-chapter-item"
          >
            第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
            <el-tag v-if="ch.status >= 1" size="small" type="success" class="regen-chapter-tag">已有正文</el-tag>
            <el-tag v-else size="small" type="info" class="regen-chapter-tag">未生成</el-tag>
          </el-checkbox>
        </el-checkbox-group>
        <template #footer>
          <CyberButton plain @click="regenDialogVisible = false">取消</CyberButton>
          <CyberButton :disabled="!regenSelectedIds.length || isGenerating" @click="confirmBatchRegenerate">
            {{ isGenerating ? '生成中...' : `开始重生成 (${regenSelectedIds.length} 章)` }}
          </CyberButton>
        </template>
      </el-dialog>

      <StreamConsole
        v-if="shortStoryMode"
        :visible="showShortStoryAiConsole"
        :text="cleanedAiStreamText"
        title="模型交互"
        :badge="shortStoryAiBadge"
        :typewriter="isGenerating || isPolishing"
        :max-height="shortStoryAiExpanded || isGenerating || isPolishing ? 360 : 0"
        class-name="stream-box ai-interaction-console"
      >
        <template #header>
          <div class="stream-header">
            <span>{{ shortStoryAiStatusLabel }}</span>
            <div class="stream-header-actions">
              <CyberButton
                v-if="store.aiStreamText.trim() && !isGenerating && !isPolishing"
                plain
                @click="shortStoryAiExpanded = !shortStoryAiExpanded"
              >
                {{ shortStoryAiExpanded ? '收起交互' : '展开交互' }}
              </CyberButton>
              <CyberButton v-if="isGenerating && currentJobId" plain @click="pauseGeneration">暂停</CyberButton>
            </div>
          </div>
        </template>
      </StreamConsole>

      <StreamConsole
        v-else
        :visible="!!streamingText"
        :text="cleanedStreamingText"
        :max-height="360"
        class-name="stream-box"
      >
        <template #header>
          <div class="stream-header">
            <span>正在生成第{{ currentGenNum }}章...</span>
            <CyberButton v-if="isGenerating && currentJobId" plain @click="pauseGeneration">暂停</CyberButton>
          </div>
        </template>
      </StreamConsole>

      <div
        v-if="selectedId && !streamingText && !(shortStoryMode && (isGenerating || isPolishing))"
        class="content-area"
        :class="{ 'content-area--short': shortStoryMode }"
      >
        <el-tabs v-model="contentTab" @tab-change="onContentTabChange">
          <el-tab-pane label="正文" name="text">
            <div v-if="shortStoryMode && fanqieCopyText" class="short-copy-toolbar">
              <CyberButton plain @click="copyForFanqie">复制正文（适配番茄粘贴）</CyberButton>
              <span class="short-copy-hint">段间空行 + 段首「　　」缩进；粘贴到番茄编辑器即可保留段落</span>
            </div>
            <div class="chapter-text" :class="{ 'chapter-text--short': shortStoryMode }">
              <h3 v-if="!shortStoryMode">第{{ selectedChapter?.chapterNumber }}章 {{ selectedChapter?.title }}</h3>
              <h3 v-else>{{ currentContent?.title || store.currentProject?.title }}</h3>
              <el-empty
                v-if="!hasSelectedChapterContent"
                description="本章尚未生成正文，请点击上方「生成本章」或「按顺序逐章生成」。"
              />
              <el-empty
                v-else-if="!(shortStoryMode ? fanqieCopyText : splitParagraphs(currentContent?.content).length)"
                description="正文内容为空或仍在保存中，请稍后重新点击章节或重新生成本章。"
              />
              <pre v-else-if="shortStoryMode" class="chapter-text-pre">{{ fanqieCopyText }}</pre>
              <template v-else>
                <p v-for="(p, i) in splitParagraphs(currentContent?.content)" :key="i" class="para">{{ p }}</p>
              </template>
            </div>
          </el-tab-pane>
          <el-tab-pane :label="shortStoryMode ? '短篇 SKILL' : '章节 SKILL'" name="skill">
            <div class="chapter-skill-panel">
              <el-alert
                type="info"
                :closable="false"
                show-icon
                class="skill-hint"
                :title="shortStoryMode
                  ? '短篇 SKILL 写入 writing_skill.md，生成与润色时注入模型。刷新将按大纲与已有正文强化钩子、节奏与反转约束（非分章 SKILL）。'
                  : '章节 SKILL 会随正文生成一并注入模型；全书 writing_skill.md 已内置场景锚定、开篇钩子、紧凑节奏与去 AI 味约束。可在此补充本章场景氛围与禁用句式。'"
              />
              <div class="skill-actions-bar">
                <CyberButton @click="genChapterSkill" :disabled="genSkillLoading">
                  {{ genSkillLoading ? 'SKILL 生成中...' : shortStoryMode ? '刷新短篇 SKILL' : '生成/刷新 SKILL' }}
                </CyberButton>
                <CyberButton plain @click="editSkillMode = !editSkillMode">
                  {{ editSkillMode ? '完成编辑' : '编辑 SKILL' }}
                </CyberButton>
              </div>
              <el-input v-if="editSkillMode" v-model="chapterSkillText" type="textarea" :rows="15" />
              <el-scrollbar v-else max-height="400">
                <pre class="skill-display">{{ chapterSkillText || (shortStoryMode ? '(尚未加载短篇 SKILL)' : '(尚未生成章节 SKILL)') }}</pre>
              </el-scrollbar>
            </div>
          </el-tab-pane>
        </el-tabs>
      </div>
    </template>
  </CyberCard>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import type { TabPaneName } from 'element-plus';
import { ElMessage, ElMessageBox } from 'element-plus';
import { useNovelStore } from '../../stores/novel';
import { getSharedNovelHub } from '../../api/novelHub';
import StreamConsole from './StreamConsole.vue';
import {
  getChapterSkill as apiGetSkill,
  generateChapterSkill as apiGenSkill,
  detectChapterTypos,
  applyTypoFixes,
  checkSensitiveWordsChaptersViaHub,
  checkConsistencyChaptersViaHub,
  applySensitiveWordFixes,
  type DetectTyposBatchResult,
  type CheckSensitiveWordsBatchResult,
  type SensitiveWordFixDecision,
  type TypoFixDecision
} from '../../api/novel';
import { stripGeneratedMeta, stripGeneratedMetaKeepPrompt } from '../../utils/novelContentClean';
import CyberCard from '../CyberCard.vue';
import CyberButton from '../CyberButton.vue';
import { copyTextForFanqieEditor, formatTextForFanqieCopy } from '../../utils/novelTextCopy';
import { buildPolishEngagementPreset, getAudienceLabel } from '../../utils/novelEngagementPresets';

const store = useNovelStore();
const props = defineProps<{ embedded?: boolean; shortStoryMode?: boolean }>();
const shortStoryMode = computed(() => props.shortStoryMode === true);
/** 短篇：生成结束后默认收起模型交互，避免占满视口挡住正文 */
const shortStoryAiExpanded = ref(false);
const selectedId = ref<string | null>(null);
const currentGenId = ref<string | null>(null);
const currentGenNum = ref(0);
const streamingText = ref('');
const currentJobId = ref<string | null>(null);
const isGenerating = ref(false);
const contentTab = ref<'text' | 'skill'>('text');
const chapterSkillText = ref('');
const editSkillMode = ref(false);
const genSkillLoading = ref(false);
const minWordCount = ref(3000);
const polishInstruction = ref('');
const polishDialogVisible = ref(false);
const polishSelectedIds = ref<string[]>([]);
const isPolishing = ref(false);

const typoDialogVisible = ref(false);
const typoStep = ref<'select' | 'review'>('select');
const typoSelectedIds = ref<string[]>([]);
const typoResults = ref<DetectTyposBatchResult | null>(null);
const typoAcceptMap = ref<Record<string, boolean>>({});
const isTypoDetecting = ref(false);
const isTypoApplying = ref(false);

const sensitiveDialogVisible = ref(false);
const sensitiveStep = ref<'select' | 'review'>('select');
const sensitiveSelectedIds = ref<string[]>([]);
const sensitiveResults = ref<CheckSensitiveWordsBatchResult | null>(null);
const sensitiveAcceptMap = ref<Record<string, boolean>>({});
const sensitiveReplacementMap = ref<Record<string, string>>({});
const isSensitiveChecking = ref(false);
const isSensitiveApplying = ref(false);
const sensitiveAiStreamText = ref('');
const sensitiveAiOperation = ref('');
const sensitiveProgressLabel = ref('');
const sensitiveCheckedCount = ref(0);

const regenDialogVisible = ref(false);
const regenSelectedIds = ref<string[]>([]);
const regenRefreshSkillBefore = ref(true);

const consistencyDialogVisible = ref(false);
const consistencySelectedIds = ref<string[]>([]);
const isConsistencyChecking = ref(false);
const consistencyAiStreamText = ref('');
const consistencyProgressLabel = ref('');

interface GenerateChapterOptions {
  refreshSkillBefore?: boolean;
  refreshSkillAfter?: boolean;
}

interface TypoFlatRow {
  key: string;
  chapterId: string;
  chapterNumber: number;
  typoId: string;
  original: string;
  suggestion: string;
  reason?: string;
  contextSnippet?: string;
}

interface SensitiveFlatRow {
  key: string;
  hitId: string;
  chapterId: string;
  chapterNumber: number;
  word: string;
  canonicalWord?: string;
  categoryName: string;
  severity: string;
  replacement: string;
  replacementReason?: string;
  contextSnippet: string;
  position: number;
}

const sensitiveFlatItems = computed<SensitiveFlatRow[]>(() => {
  if (!sensitiveResults.value) return [];
  const rows: SensitiveFlatRow[] = [];
  for (const ch of sensitiveResults.value.chapters) {
    for (const hit of ch.hits) {
      rows.push({
        key: `${ch.chapterId}:${hit.id}`,
        hitId: hit.id,
        chapterId: ch.chapterId,
        chapterNumber: ch.chapterNumber,
        word: hit.word,
        canonicalWord: hit.canonicalWord,
        categoryName: hit.categoryName,
        severity: hit.severity,
        replacement: hit.replacement ?? '',
        replacementReason: hit.replacementReason,
        contextSnippet: hit.contextSnippet,
        position: hit.position
      });
    }
  }
  return rows;
});

const sensitiveAcceptedCount = computed(() =>
  sensitiveFlatItems.value.filter(row => sensitiveAcceptMap.value[row.key]).length
);

const sensitiveAiOperationLabel = computed(() => {
  switch (sensitiveAiOperation.value) {
    case 'sensitive_detect':
      return 'AI 补充检测';
    case 'sensitive_replace':
      return 'AI 替换建议';
    default:
      return 'AI 交互';
  }
});

const typoFlatItems = computed<TypoFlatRow[]>(() => {
  if (!typoResults.value) return [];
  const rows: TypoFlatRow[] = [];
  for (const ch of typoResults.value.chapters) {
    for (const typo of ch.typos) {
      rows.push({
        key: `${ch.chapterId}:${typo.id}`,
        chapterId: ch.chapterId,
        chapterNumber: ch.chapterNumber,
        typoId: typo.id,
        original: typo.original,
        suggestion: typo.suggestion,
        reason: typo.reason,
        contextSnippet: typo.contextSnippet
      });
    }
  }
  return rows;
});

const typoAcceptedCount = computed(() =>
  typoFlatItems.value.filter(row => typoAcceptMap.value[row.key]).length
);

const generatedChapters = computed(() =>
  [...store.chapters]
    .filter(c => c.status >= 1)
    .sort((a, b) => a.chapterNumber - b.chapterNumber)
);
const allChaptersSorted = computed(() =>
  [...store.chapters].sort((a, b) => a.chapterNumber - b.chapterNumber)
);
const maxWordLimit = computed(() => store.currentProject?.maxWordCount ?? 10000);
const audienceLabel = computed(() =>
  store.currentProject ? getAudienceLabel(store.currentProject.audienceGender) : ''
);
const currentWordCount = computed(() => {
  const text = currentContent.value?.content || streamingText.value;
  if (!text) return 0;
  return text.replace(/\s/g, '').length;
});
const selectedChapter = computed(() =>
  selectedId.value ? store.chapters.find(c => c.id === selectedId.value) : null
);
const currentContent = computed(() => selectedId.value ? store.chapterContents[selectedId.value] : null);
const hasSelectedChapterContent = computed(() =>
  (selectedChapter.value?.status ?? 0) >= 1 || !!currentContent.value?.content?.trim()
);
const fanqieCopyText = computed(() => formatTextForFanqieCopy(currentContent.value?.content));

const showShortStoryAiConsole = computed(() =>
  shortStoryMode.value && (isGenerating.value || isPolishing.value || !!store.aiStreamText.trim())
);

const shortStoryAiBadge = computed(() => {
  if (isPolishing.value) return '润色';
  if (isGenerating.value) return '正文生成';
  return '短篇';
});

const shortStoryAiStatusLabel = computed(() => {
  if (isPolishing.value) return '模型交互 · 润色与一致性检查中...';
  if (isGenerating.value) return '模型交互 · 短篇正文生成中...';
  return '模型交互 · 最近一次 AI 输出';
});

const cleanedStreamingText = computed(() => stripGeneratedMeta(streamingText.value));
const cleanedAiStreamText = computed(() =>
  shortStoryMode.value
    ? stripGeneratedMetaKeepPrompt(store.aiStreamText)
    : stripGeneratedMeta(store.aiStreamText)
);

async function copyForFanqie() {
  const ok = await copyTextForFanqieEditor(currentContent.value?.content);
  if (ok) ElMessage.success('已复制，可直接粘贴到番茄编辑器');
  else ElMessage.warning('暂无正文可复制');
}

function onChapterChange(id: string | number | boolean | undefined) {
  if (typeof id !== 'string') return;
  selectChapter(id);
}

function onContentTabChange(name: TabPaneName) {
  if (name === 'skill') {
    void loadChapterSkill();
  }
}

function selectChapter(id: string) {
  selectedId.value = id;
  contentTab.value = 'text';
  chapterSkillText.value = '';
  editSkillMode.value = false;
  const chapter = store.chapters.find(c => c.id === id);
  if (shortStoryMode.value) {
    const existing = store.chapterContents[id]?.content?.replace(/\s/g, '').length ?? 0;
    minWordCount.value = Math.max(500, Math.floor(existing * 0.85) || 500);
  } else {
    minWordCount.value = chapter?.wordCountTarget || 3000;
  }
  if (!store.chapterContents[id]) {
    store.loadChapterContent(id);
  }
}

function splitParagraphs(text?: string): string[] {
  if (!text) return [];
  return text.split('\n').filter(p => p.trim().length > 0);
}

async function generateSingle(
  chapterId: string,
  resumeJobId?: string,
  options?: GenerateChapterOptions
): Promise<void> {
  if (!store.currentProject) return;
  store.error = '';
  store.aiStreamText = '';

  const chapter = store.chapters.find(c => c.id === chapterId);
  const chapterLabel = chapter ? `第${chapter.chapterNumber}章` : '本章';

  if (options?.refreshSkillBefore) {
    store.addWorkflowLog('content', `${chapterLabel}：生成前刷新章节 SKILL...`, 'info');
    await genChapterSkillFor(chapterId, { updateUi: selectedId.value === chapterId });
  }

  const hub = await getSharedNovelHub();
  store.bindJobStreamHandlers(hub);
  currentGenId.value = chapterId;
  streamingText.value = '';
  currentJobId.value = null;
  currentGenNum.value = chapter?.chapterNumber ?? store.chapters.findIndex(c => c.id === chapterId) + 1;
  isGenerating.value = true;

  await new Promise<void>((resolve, reject) => {
    const cleanup = () => {
      hub.off('JobStarted', onJobStarted);
      hub.off('ContentChunk', onContentChunk);
      hub.off('ContentCompleted', onContentCompleted);
      hub.off('ContentFailed', onContentFailed);
      hub.off('JobPaused', onJobPaused);
    };

    const onJobStarted = (p: { jobId: string }) => {
      currentJobId.value = p.jobId;
    };

    const onContentChunk = (p: { chapterId: string; text: string }) => {
      if (p.chapterId === chapterId) streamingText.value += p.text;
    };

    const onContentCompleted = async (p: { chapterId: string }) => {
      cleanup();
      const finalText = stripGeneratedMeta(streamingText.value);
      selectedId.value = p.chapterId;
      store.finishStreaming(p.chapterId, finalText);
      streamingText.value = '';
      currentGenId.value = null;
      currentJobId.value = null;
      isGenerating.value = false;
      await store.refreshChapters();
      try {
        await store.refreshCharacters();
        store.addWorkflowLog('content', '本章人物已同步至人物库', 'success');
      } catch {
        // 正文已保存，人物同步失败不阻断流程
      }
      if (selectedId.value === chapterId) {
        await store.loadChapterContent(chapterId);
      }
      if (options?.refreshSkillAfter !== false && !shortStoryMode.value) {
        try {
          await genChapterSkillFor(chapterId, { updateUi: selectedId.value === chapterId });
        } catch (e: unknown) {
          store.error = e instanceof Error ? e.message : '章节 SKILL 生成失败（正文已保存）';
        }
      }
      contentTab.value = 'text';
      await store.loadJobs(store.currentProject!.id);
      resolve();
    };

    const onContentFailed = (p: { message: string }) => {
      cleanup();
      store.error = `生成失败: ${p.message}`;
      streamingText.value = '';
      currentGenId.value = null;
      currentJobId.value = null;
      isGenerating.value = false;
      reject(new Error(p.message));
    };

    const onJobPaused = async () => {
      cleanup();
      isGenerating.value = false;
      currentGenId.value = null;
      await store.loadJobs(store.currentProject!.id);
      resolve();
    };

    hub.on('JobStarted', onJobStarted);
    hub.on('ContentChunk', onContentChunk);
    hub.on('ContentCompleted', onContentCompleted);
    hub.on('ContentFailed', onContentFailed);
    hub.on('JobPaused', onJobPaused);

    hub.invoke('GenerateChapterContent', store.currentProject!.id, chapterId, resumeJobId ?? null).catch((e) => {
      cleanup();
      isGenerating.value = false;
      currentGenId.value = null;
      reject(e instanceof Error ? e : new Error(String(e)));
    });
  });
}

async function pauseGeneration() {
  if (currentJobId.value) {
    await store.pauseJobViaHub(currentJobId.value);
    isGenerating.value = false;
  }
}

async function generateSequential() {
  if (!store.currentProject) return;
  store.error = '';
  const unsorted = [...store.chapters].sort((a, b) => a.chapterNumber - b.chapterNumber);

  for (const ch of unsorted) {
    if (ch.status >= 1) continue;
    try {
      await generateSingle(ch.id);
    } catch {
      break;
    }
    if (store.error) break;
  }
}

async function runCheck() {
  if (!selectedId.value) return;
  await store.runConsistencyCheck(selectedId.value);
}

function applyEngagementPolishPreset() {
  const gender = store.currentProject?.audienceGender ?? 3;
  polishInstruction.value = buildPolishEngagementPreset(gender, shortStoryMode.value);
  ElMessage.success(`已填入「爽点强化润色」预设（${getAudienceLabel(gender)}）`);
}

function openConsistencyDialog() {
  consistencySelectedIds.value = selectedId.value && generatedChapters.value.some(c => c.id === selectedId.value)
    ? [selectedId.value]
    : generatedChapters.value.map(c => c.id);
  consistencyDialogVisible.value = true;
}

function resetConsistencyDialog() {
  consistencySelectedIds.value = [];
  consistencyAiStreamText.value = '';
  consistencyProgressLabel.value = '';
}

function selectAllConsistencyChapters() {
  consistencySelectedIds.value = generatedChapters.value.map(c => c.id);
}

function clearConsistencySelection() {
  consistencySelectedIds.value = [];
}

function sortChapterIds(ids: string[]) {
  const order = new Map(generatedChapters.value.map((ch, idx) => [ch.id, idx]));
  return [...ids].sort((a, b) => (order.get(a) ?? 0) - (order.get(b) ?? 0));
}

async function confirmBatchConsistency() {
  if (!store.currentProject || !consistencySelectedIds.value.length) return;
  isConsistencyChecking.value = true;
  store.error = '';
  consistencyAiStreamText.value = '';
  consistencyProgressLabel.value = '准备检查...';
  const total = consistencySelectedIds.value.length;

  try {
    const chapterIds = sortChapterIds(consistencySelectedIds.value);
    let done = 0;
    await checkConsistencyChaptersViaHub(store.currentProject.id, chapterIds, {
      onProgress: p => {
        if (p.phase === '一致性检查' && p.chapterNumber != null) {
          consistencyAiStreamText.value += `\n\n━━ 第 ${p.chapterNumber} 章 ━━\n`;
        }
        if (p.currentIndex != null && p.totalChapters != null) {
          consistencyProgressLabel.value = `第 ${p.currentIndex} / ${p.totalChapters} 章${p.chapterNumber != null ? `（第${p.chapterNumber}章）` : ''}：${p.phase}`;
        }
      },
      onStreamChunk: text => {
        consistencyAiStreamText.value += text;
      },
      onChapterDone: p => {
        done += 1;
        store.consistencyReports[p.chapterId] = p.result;
        store.logConsistencyReport(p.chapterId, p.result, 'check');
      }
    });
    consistencyDialogVisible.value = false;
    ElMessage.success(`已完成 ${done || total} 章一致性检查，报告见 WRITER CONSOLE`);
  } catch (e) {
    const msg = e instanceof Error ? e.message : '批量一致性检查失败';
    store.error = msg;
    store.addWorkflowLog('check', msg, 'error');
    ElMessage.error(msg);
  } finally {
    isConsistencyChecking.value = false;
    consistencyProgressLabel.value = '';
  }
}

function openRegenDialog() {
  regenSelectedIds.value = selectedId.value
    ? [selectedId.value]
    : generatedChapters.value.length
      ? generatedChapters.value.map(c => c.id)
      : allChaptersSorted.value.slice(0, 1).map(c => c.id);
  regenRefreshSkillBefore.value = true;
  regenDialogVisible.value = true;
}

function resetRegenDialog() {
  regenSelectedIds.value = [];
}

function selectAllRegenChapters() {
  regenSelectedIds.value = allChaptersSorted.value.map(c => c.id);
}

function clearRegenSelection() {
  regenSelectedIds.value = [];
}

async function confirmBatchRegenerate() {
  if (!regenSelectedIds.value.length || !store.currentProject) return;

  const ordered = allChaptersSorted.value.filter(ch => regenSelectedIds.value.includes(ch.id));
  const overwriteCount = ordered.filter(ch => ch.status >= 1).length;

  if (overwriteCount > 0) {
    try {
      await ElMessageBox.confirm(
        `将按章节顺序重新生成 ${ordered.length} 章，其中 ${overwriteCount} 章已有正文将被覆盖。${regenRefreshSkillBefore.value ? '每章生成前会先刷新章节 SKILL。' : ''}`,
        '确认选章重生成',
        { type: 'warning', confirmButtonText: '开始生成', cancelButtonText: '取消' }
      );
    } catch {
      return;
    }
  }

  regenDialogVisible.value = false;
  store.error = '';
  let success = 0;
  let failed = 0;

  for (const ch of ordered) {
    selectChapter(ch.id);
    store.addWorkflowLog(
      'content',
      `开始重生成第${ch.chapterNumber}章${regenRefreshSkillBefore.value ? '（生成前刷新 SKILL）' : ''}...`,
      'info'
    );
    try {
      await generateSingle(ch.id, undefined, {
        refreshSkillBefore: regenRefreshSkillBefore.value,
        refreshSkillAfter: true
      });
      success += 1;
    } catch {
      failed += 1;
      break;
    }
    if (store.error) break;
  }

  if (failed) {
    ElMessage.warning(`重生成完成：成功 ${success} 章，失败或中断 ${failed} 章`);
  } else if (success) {
    ElMessage.success(`已成功重生成 ${success} 章`);
  }
}

function openPolishDialog() {
  polishSelectedIds.value = selectedId.value && generatedChapters.value.some(c => c.id === selectedId.value)
    ? [selectedId.value]
    : generatedChapters.value.map(c => c.id);
  polishDialogVisible.value = true;
}

function selectAllPolishChapters() {
  polishSelectedIds.value = generatedChapters.value.map(c => c.id);
}

function clearPolishSelection() {
  polishSelectedIds.value = [];
}

async function confirmBatchPolish() {
  if (!polishSelectedIds.value.length) return;
  isPolishing.value = true;
  store.error = '';
  try {
    const { success, failed } = await polishChaptersViaHub(
      sortChapterIds(polishSelectedIds.value),
      minWordCount.value,
      polishInstruction.value || undefined
    );
    if (selectedId.value) {
      await store.loadChapterContent(selectedId.value);
    }
    polishDialogVisible.value = false;
    if (failed) {
      ElMessage.warning(`批量润色完成：成功 ${success} 章，失败 ${failed} 章`);
    } else {
      ElMessage.success(shortStoryMode.value
        ? `已成功润色 ${success} 篇，交互记录见上方模型交互面板`
        : `已成功润色 ${success} 章，报告见 WRITER CONSOLE`);
    }
  } finally {
    isPolishing.value = false;
  }
}

async function polishChaptersViaHub(
  chapterIds: string[],
  minWords: number,
  instruction?: string
): Promise<{ success: number; failed: number }> {
  if (!store.currentProject) return { success: 0, failed: 0 };

  let success = 0;
  let failed = 0;
  for (const chapterId of chapterIds) {
    store.aiStreamText = '';
    const chapter = store.chapters.find(c => c.id === chapterId);
    const label = chapter ? `第${chapter.chapterNumber}章` : chapterId.slice(0, 8);
    store.addWorkflowLog('polish', `开始润色 ${label}（一致性检查 + 去 AI 味）...`, 'info');

    const hub = await getSharedNovelHub();
    store.bindJobStreamHandlers(hub);

    try {
      await new Promise<void>((resolve, reject) => {
        const cleanup = () => {
          hub.off('ConsistencyCompleted', onConsistency);
          hub.off('PolishCompleted', onCompleted);
          hub.off('WorkflowFailed', onFailed);
          hub.off('JobPaused', onPaused);
        };

        const onConsistency = (result: { passed: boolean; reportMarkdown: string }) => {
          const consistencyResult = { passed: result.passed, reportMarkdown: result.reportMarkdown };
          store.consistencyReports[chapterId] = consistencyResult;
          store.logConsistencyReport(chapterId, consistencyResult, 'polish');
        };

        const onCompleted = async (p: { chapterId: string; content?: string }) => {
          cleanup();
          if (p.chapterId === chapterId && p.content) {
            store.finishStreaming(chapterId, p.content);
            if (chapter) chapter.status = 2;
          }
          await store.loadJobs(store.currentProject!.id);
          resolve();
        };

        const onFailed = (p: { message?: string }) => {
          cleanup();
          reject(new Error(p.message || '润色失败'));
        };

        const onPaused = () => {
          cleanup();
          resolve();
        };

        hub.on('ConsistencyCompleted', onConsistency);
        hub.on('PolishCompleted', onCompleted);
        hub.on('WorkflowFailed', onFailed);
        hub.on('JobPaused', onPaused);

        hub.invoke(
          'CheckAndPolishChapter',
          store.currentProject!.id,
          chapterId,
          minWords,
          instruction ?? null,
          null
        ).catch(err => {
          cleanup();
          reject(err instanceof Error ? err : new Error(String(err)));
        });
      });
      success += 1;
      store.addWorkflowLog('polish', `${label} 润色完成`, 'success');
    } catch (e) {
      failed += 1;
      const msg = e instanceof Error ? e.message : '润色失败';
      store.error = msg;
      store.addWorkflowLog('polish', `${label} 润色失败：${msg}`, 'error');
    }
  }

  return { success, failed };
}

function openTypoDialog() {
  typoStep.value = 'select';
  typoResults.value = null;
  typoAcceptMap.value = {};
  typoSelectedIds.value = selectedId.value && generatedChapters.value.some(c => c.id === selectedId.value)
    ? [selectedId.value]
    : generatedChapters.value.map(c => c.id);
  typoDialogVisible.value = true;
}

function resetTypoDialog() {
  typoStep.value = 'select';
  typoResults.value = null;
  typoAcceptMap.value = {};
  typoSelectedIds.value = [];
}

function selectAllTypoChapters() {
  typoSelectedIds.value = generatedChapters.value.map(c => c.id);
}

function clearTypoSelection() {
  typoSelectedIds.value = [];
}

function initTypoAcceptMap() {
  const map: Record<string, boolean> = {};
  for (const row of typoFlatItems.value) {
    map[row.key] = true;
  }
  typoAcceptMap.value = map;
}

function selectAllTypoFixes() {
  for (const row of typoFlatItems.value) {
    typoAcceptMap.value[row.key] = true;
  }
}

function clearTypoFixes() {
  for (const row of typoFlatItems.value) {
    typoAcceptMap.value[row.key] = false;
  }
}

async function runTypoDetect() {
  if (!store.currentProject || !typoSelectedIds.value.length) return;
  isTypoDetecting.value = true;
  store.error = '';
  store.addWorkflowLog('typo', `开始识别 ${typoSelectedIds.value.length} 章错别字...`, 'info');
  try {
    typoResults.value = await detectChapterTypos(store.currentProject.id, typoSelectedIds.value);
    initTypoAcceptMap();
    typoStep.value = 'review';
    store.addWorkflowLog(
      'typo',
      `识别完成：共 ${typoResults.value.totalTypoCount} 处疑似错别字，请确认是否替换`,
      typoResults.value.totalTypoCount ? 'warn' : 'success'
    );
    if (!typoResults.value.totalTypoCount) {
      ElMessage.success('未识别到明显错别字');
    }
  } catch (e) {
    const msg = e instanceof Error ? e.message : '错别字识别失败';
    store.error = msg;
    store.addWorkflowLog('typo', msg, 'error');
    ElMessage.error(msg);
  } finally {
    isTypoDetecting.value = false;
  }
}

async function confirmTypoApply() {
  if (!store.currentProject || !typoFlatItems.value.length) return;
  const fixes: TypoFixDecision[] = typoFlatItems.value
    .filter(row => typoAcceptMap.value[row.key])
    .map(row => ({
      chapterId: row.chapterId,
      typoId: row.typoId,
      original: row.original,
      suggestion: row.suggestion,
      accept: true,
      contextSnippet: row.contextSnippet
    }));

  if (!fixes.length) {
    ElMessage.warning('请至少选择一处要替换的错别字');
    return;
  }

  isTypoApplying.value = true;
  store.error = '';
  try {
    const result = await applyTypoFixes(store.currentProject.id, fixes);
    for (const ch of result.chapters) {
      if (ch.content) {
        const chapter = store.chapters.find(c => c.id === ch.chapterId);
        store.chapterContents[ch.chapterId] = {
          chapterId: ch.chapterId,
          chapterNumber: chapter?.chapterNumber ?? 0,
          title: chapter?.title,
          content: ch.content
        };
      }
    }
    if (selectedId.value) {
      await store.loadChapterContent(selectedId.value);
    }
    store.addWorkflowLog('typo', `已应用 ${result.totalApplied} 处错别字替换`, 'success');
    ElMessage.success(`已成功替换 ${result.totalApplied} 处错别字`);
    typoDialogVisible.value = false;
  } catch (e) {
    const msg = e instanceof Error ? e.message : '替换失败';
    store.error = msg;
    store.addWorkflowLog('typo', msg, 'error');
    ElMessage.error(msg);
  } finally {
    isTypoApplying.value = false;
  }
}

function openSensitiveDialog() {
  sensitiveStep.value = 'select';
  sensitiveResults.value = null;
  sensitiveAcceptMap.value = {};
  sensitiveReplacementMap.value = {};
  sensitiveSelectedIds.value = selectedId.value && generatedChapters.value.some(c => c.id === selectedId.value)
    ? [selectedId.value]
    : generatedChapters.value.map(c => c.id);
  sensitiveDialogVisible.value = true;
}

function resetSensitiveDialog() {
  sensitiveStep.value = 'select';
  sensitiveResults.value = null;
  sensitiveSelectedIds.value = [];
  sensitiveAcceptMap.value = {};
  sensitiveReplacementMap.value = {};
  sensitiveAiStreamText.value = '';
  sensitiveAiOperation.value = '';
  sensitiveProgressLabel.value = '';
  sensitiveCheckedCount.value = 0;
}

function initSensitiveMaps() {
  const acceptMap: Record<string, boolean> = {};
  const replacementMap: Record<string, string> = {};
  for (const row of sensitiveFlatItems.value) {
    acceptMap[row.key] = true;
    replacementMap[row.key] = row.replacement;
  }
  sensitiveAcceptMap.value = acceptMap;
  sensitiveReplacementMap.value = replacementMap;
}

function selectAllSensitiveFixes() {
  for (const row of sensitiveFlatItems.value) {
    sensitiveAcceptMap.value[row.key] = true;
  }
}

function clearSensitiveFixes() {
  for (const row of sensitiveFlatItems.value) {
    sensitiveAcceptMap.value[row.key] = false;
  }
}

function selectAllSensitiveChapters() {
  sensitiveSelectedIds.value = generatedChapters.value.map(c => c.id);
}

function clearSensitiveSelection() {
  sensitiveSelectedIds.value = [];
}

function sortSensitiveChapterIds(ids: string[]) {
  const order = new Map(generatedChapters.value.map((ch, idx) => [ch.id, idx]));
  return [...ids].sort((a, b) => (order.get(a) ?? 0) - (order.get(b) ?? 0));
}

async function runSensitiveCheckViaHub(chapterIds: string[]) {
  if (!store.currentProject) throw new Error('未选择小说项目');
  sensitiveAiStreamText.value = '';
  sensitiveAiOperation.value = '';
  sensitiveProgressLabel.value = '准备校验...';
  sensitiveCheckedCount.value = 0;

  return checkSensitiveWordsChaptersViaHub(
    store.currentProject.id,
    sortSensitiveChapterIds(chapterIds),
    true,
    true,
    {
      onProgress: p => {
        if (p.phase === '开始校验' && p.chapterNumber != null) {
          sensitiveAiStreamText.value += `\n\n━━ 第 ${p.chapterNumber} 章 ━━\n`;
        }
        if (p.currentIndex != null && p.totalChapters != null) {
          sensitiveProgressLabel.value = `第 ${p.currentIndex} / ${p.totalChapters} 章${p.chapterNumber != null ? `（第${p.chapterNumber}章）` : ''}：${p.phase}`;
        } else if (p.chapterNumber != null) {
          sensitiveProgressLabel.value = `第 ${p.chapterNumber} 章：${p.phase}`;
        } else {
          sensitiveProgressLabel.value = p.phase;
        }
      },
      onStreamChunk: (operation, text) => {
        sensitiveAiOperation.value = operation;
        sensitiveAiStreamText.value += text;
      },
      onChapterDone: () => {
        sensitiveCheckedCount.value += 1;
      }
    }
  );
}

async function runSensitiveCheck() {
  if (!store.currentProject || !sensitiveSelectedIds.value.length) return;
  isSensitiveChecking.value = true;
  store.error = '';
  const total = sensitiveSelectedIds.value.length;
  store.addWorkflowLog('sensitive', `开始逐章校验 ${total} 章敏感词（词库扫描 + AI 补检 + 替换建议）...`, 'info');
  try {
    sensitiveResults.value = await runSensitiveCheckViaHub(sensitiveSelectedIds.value);
    initSensitiveMaps();
    sensitiveStep.value = 'review';
    const hitCount = sensitiveResults.value.totalHitCount;
    store.addWorkflowLog(
      'sensitive',
      hitCount
        ? `校验完成（${total} 章）：${hitCount} 处敏感词，已生成替换建议，请确认后应用`
        : `校验完成（${total} 章）：未发现词库中的敏感词`,
      hitCount ? 'warn' : 'success'
    );
    if (!hitCount) {
      ElMessage.success('未发现词库中的敏感词');
    } else {
      ElMessage.warning(`发现 ${hitCount} 处敏感词，请确认 AI 替换建议`);
    }
  } catch (e) {
    const msg = e instanceof Error ? e.message : '敏感词校验失败';
    store.error = msg;
    store.addWorkflowLog('sensitive', msg, 'error');
    ElMessage.error(msg);
  } finally {
    isSensitiveChecking.value = false;
    sensitiveProgressLabel.value = '';
  }
}

async function confirmSensitiveApply() {
  if (!store.currentProject || !sensitiveFlatItems.value.length) return;
  const fixes: SensitiveWordFixDecision[] = sensitiveFlatItems.value
    .filter(row => sensitiveAcceptMap.value[row.key])
    .map(row => ({
      chapterId: row.chapterId,
      hitId: row.hitId,
      word: row.word,
      replacement: (sensitiveReplacementMap.value[row.key] ?? row.replacement).trim(),
      accept: true,
      position: row.position,
      contextSnippet: row.contextSnippet
    }))
    .filter(row => row.replacement);

  if (!fixes.length) {
    ElMessage.warning('请至少选择一处要替换的敏感词');
    return;
  }

  isSensitiveApplying.value = true;
  store.error = '';
  try {
    const result = await applySensitiveWordFixes(store.currentProject.id, fixes);
    const affectedIds = new Set(result.chapters.map(ch => ch.chapterId));
    for (const ch of result.chapters) {
      if (ch.content) {
        const chapter = store.chapters.find(c => c.id === ch.chapterId);
        store.chapterContents[ch.chapterId] = {
          chapterId: ch.chapterId,
          chapterNumber: chapter?.chapterNumber ?? 0,
          title: chapter?.title,
          content: ch.content
        };
      }
    }
    await Promise.all([...affectedIds].map(id => store.loadChapterContent(id)));

    const msgParts = [`已替换 ${result.totalApplied} 处`];
    if (result.totalSkipped > 0) msgParts.push(`跳过 ${result.totalSkipped} 处`);
    if (result.totalRemainingHits > 0) msgParts.push(`仍有 ${result.totalRemainingHits} 处敏感词`);
    const summary = msgParts.join('，');

    store.addWorkflowLog(
      'sensitive',
      result.totalRemainingHits > 0 || result.totalSkipped > 0
        ? `${summary}，请复查`
        : `${summary}，正文已保存`,
      result.totalRemainingHits > 0 || result.totalSkipped > 0 ? 'warn' : 'success'
    );

    if (result.totalSkipped > 0) {
      ElMessage.warning(summary);
    } else if (result.totalRemainingHits > 0) {
      ElMessage.warning(`${summary}，建议再次校验`);
    } else {
      ElMessage.success(`${summary}，已写入章节正文`);
    }

    if (result.totalRemainingHits > 0 || result.totalSkipped > 0) {
      isSensitiveChecking.value = true;
      sensitiveStep.value = 'select';
      try {
        sensitiveResults.value = await runSensitiveCheckViaHub([...affectedIds]);
        initSensitiveMaps();
        sensitiveStep.value = 'review';
      } finally {
        isSensitiveChecking.value = false;
        sensitiveProgressLabel.value = '';
      }
    } else {
      sensitiveDialogVisible.value = false;
    }
  } catch (e) {
    const msg = e instanceof Error ? e.message : '敏感词替换失败';
    store.error = msg;
    store.addWorkflowLog('sensitive', msg, 'error');
    ElMessage.error(msg);
  } finally {
    isSensitiveApplying.value = false;
  }
}

function openSkillPanel() {
  contentTab.value = 'skill';
  void loadChapterSkill();
}

async function loadChapterSkill() {
  if (!selectedId.value || !store.currentProject) return;
  try {
    chapterSkillText.value = await apiGetSkill(store.currentProject.id, selectedId.value);
  } catch {
    chapterSkillText.value = '(加载失败)';
  }
}

async function genChapterSkillFor(
  chapterId: string,
  options?: { updateUi?: boolean }
): Promise<string | undefined> {
  if (!store.currentProject) return;
  genSkillLoading.value = true;
  try {
    const skill = await apiGenSkill(store.currentProject.id, chapterId);
    if (options?.updateUi !== false && selectedId.value === chapterId) {
      chapterSkillText.value = skill;
      contentTab.value = 'skill';
    }
    if (shortStoryMode.value) {
      await store.refreshChapters();
      ElMessage.success('短篇 SKILL 已刷新');
    }
    return skill;
  } catch (e: unknown) {
    store.error = e instanceof Error ? e.message : (shortStoryMode.value ? '刷新短篇 SKILL 失败' : '生成章节 SKILL 失败');
    throw e;
  } finally {
    genSkillLoading.value = false;
  }
}

async function runShortStoryPolish() {
  const chapterId = selectedId.value || store.chapters[0]?.id;
  if (!chapterId) return;
  isPolishing.value = true;
  store.error = '';
  store.aiStreamText = '';
  try {
    const minWords = Math.max(500, Math.floor(currentWordCount.value * 0.85) || 500);
    const { success, failed } = await polishChaptersViaHub(
      [chapterId],
      minWords,
      polishInstruction.value || undefined
    );
    if (selectedId.value) {
      await store.loadChapterContent(selectedId.value);
    }
    await store.refreshChapters();
    if (failed) {
      ElMessage.warning('润色失败，请查看控制台');
    } else if (success) {
      ElMessage.success('短篇润色完成');
    }
  } finally {
    isPolishing.value = false;
  }
}

async function genChapterSkill() {
  if (!selectedId.value) return;
  await genChapterSkillFor(selectedId.value);
}

watch(() => store.chapters, (chapters) => {
  if (chapters.length && !selectedId.value) {
    selectedId.value = chapters[0].id;
    selectChapter(chapters[0].id);
  }
}, { immediate: true });
</script>

<style scoped>
.short-story-meta {
  display: flex;
  gap: 16px;
  margin-bottom: 12px;
  font-size: 13px;
  color: var(--el-text-color-secondary);
}

.chapter-toolbar--short .gen-controls {
  margin-top: 0;
}

.content-viewer-card {
  display: flex;
  flex-direction: column;
  min-height: 0;
  max-height: 100%;
  overflow: hidden;
}

.content-viewer-card :deep(.el-card__body) {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-gutter: stable;
}

.content-viewer-card--embedded {
  border: none;
  box-shadow: none;
  background: transparent;
  max-height: none;
  overflow: visible;
}

.content-viewer-card--embedded :deep(.el-card__header) {
  padding-left: 0;
  padding-right: 0;
}

.content-viewer-card--embedded :deep(.el-card__body) {
  padding-left: 0;
  padding-right: 0;
  flex: none;
  overflow: visible;
}

.chapter-toolbar {
  flex-shrink: 0;
  margin-bottom: 12px;
  padding: 12px 14px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: rgba(255, 255, 255, 0.72);
}

.chapter-toolbar__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 10px;
}

.chapter-toolbar__label {
  font-size: 0.88rem;
  font-weight: 600;
  color: var(--color-text);
}

.chapter-toolbar__meta {
  font-size: 0.78rem;
  color: var(--color-text-muted);
}

.chapters-scroll {
  margin-bottom: 12px;
}

.chapters-scroll :deep(.el-scrollbar__view) {
  padding-bottom: 2px;
}

.chapters-bar {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  width: 100%;
}

.chapters-bar :deep(.el-radio-button) {
  margin: 0;
}

.chapters-bar :deep(.el-radio-button__inner) {
  min-width: 38px;
  padding: 6px 10px;
  font-size: 12px;
  line-height: 1.2;
  border-radius: 6px !important;
  box-shadow: none !important;
}

.chapters-bar :deep(.el-radio-button.done .el-radio-button__inner) {
  border-color: var(--el-color-success);
  color: var(--el-color-success);
}

.chapters-bar :deep(.el-radio-button.current .el-radio-button__inner) {
  border-color: var(--el-color-warning);
  color: var(--el-color-warning);
}

.chapters-bar :deep(.el-radio-button.is-active .el-radio-button__inner) {
  background: var(--el-color-primary);
  border-color: var(--el-color-primary);
  color: #fff;
}

.gen-controls {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  padding-top: 12px;
  border-top: 1px solid var(--color-border);
}

.viewer-error-alert {
  margin-bottom: 12px;
}

.stream-box {
  margin-bottom: 12px;
}

.stream-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
}

.stream-header-actions {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-shrink: 0;
}

.content-area {
  min-height: 200px;
  padding-bottom: 32px;
}

.content-area--short {
  min-height: 280px;
}

.chapter-text {
  padding: 14px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  max-height: min(480px, 50vh);
  overflow-y: auto;
  overscroll-behavior: contain;
}

/* 短篇：正文随 step-content 整体滚动，不再套一层高度裁切 */
.chapter-text--short {
  max-height: none;
  overflow: visible;
}

.short-copy-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;
  margin-bottom: 10px;
}

.short-copy-hint {
  color: var(--color-text-secondary);
  font-size: 0.85rem;
}

.chapter-text-pre {
  margin: 0;
  padding: 0;
  white-space: pre-wrap;
  word-break: break-word;
  color: var(--color-text-secondary);
  line-height: 1.8;
  font-size: 0.95rem;
  font-family: inherit;
  background: transparent;
  border: none;
}

.chapter-text h3 {
  color: var(--color-text);
  border-bottom: 1px solid var(--color-border);
  padding-bottom: 8px;
  margin: 0 0 12px;
}

.para {
  color: var(--color-text-secondary);
  line-height: 1.8;
  text-indent: 2em;
  margin: 0 0 6px;
  font-size: 0.95rem;
}

.chapter-skill-panel {
  padding: 10px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
}

.skill-actions-bar {
  display: flex;
  gap: 8px;
  margin-bottom: 10px;
}

.skill-display {
  color: var(--color-text-secondary);
  white-space: pre-wrap;
  font-size: 0.85rem;
  line-height: 1.6;
  margin: 0;
}

.polish-options {
  margin-bottom: 10px;
}

.polish-field {
  flex: 1;
  min-width: 260px;
}

.polish-field-row {
  display: flex;
  flex-direction: column;
  gap: 8px;
  width: 100%;
}

.polish-preset-btn {
  align-self: flex-start;
}

.polish-preset-hint {
  margin: 6px 0 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.polish-dialog-hint {
  margin: 0 0 12px;
  color: var(--color-text-secondary);
  font-size: 0.9rem;
  line-height: 1.6;
}

.polish-dialog-actions {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}

.polish-dialog-count {
  margin-left: auto;
  font-size: 12px;
  color: var(--color-text-muted);
}

.polish-chapter-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
  max-height: 320px;
  overflow-y: auto;
  padding-right: 4px;
}

.polish-chapter-item {
  margin-right: 0;
}

.regen-options {
  margin-bottom: 4px;
}

.regen-chapter-tag {
  margin-left: 8px;
  vertical-align: middle;
}

.typo-review-toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 12px;
}

.typo-table {
  width: 100%;
}

.sensitive-summary {
  margin-bottom: 12px;
}

.sensitive-check-live {
  margin-top: 12px;
}

.sensitive-check-progress {
  margin: 0 0 8px;
  font-size: 13px;
  color: var(--el-text-color-secondary);
}

.sensitive-table {
  width: 100%;
}

.matrix-panel .cmd-line {
  white-space: pre-wrap;
}

.matrix-title {
  font-size: 12px;
  font-weight: 600;
  margin-bottom: 6px;
  color: var(--color-text-muted);
}
</style>
