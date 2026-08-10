<template>
  <el-container class="app-layout">
    <el-aside :width="`${sidebarWidth}px`" class="app-aside" :class="{ 'app-aside--collapsed': sidebarCollapsed }">
      <el-card shadow="never" class="brand-card">
        <div class="brand">
          <el-avatar
            shape="square"
            :size="sidebarCollapsed ? 40 : 44"
            class="brand-avatar"
          >{{ APP_BRAND.mark }}</el-avatar>
          <div v-show="!sidebarCollapsed" class="brand-text">
            <h1>{{ APP_BRAND.name }}</h1>
            <p>{{ APP_BRAND.shortTagline }}</p>
          </div>
          <el-button
            class="collapse-btn"
            text
            :title="sidebarCollapsed ? '展开导航' : '收起导航'"
            @click="toggleSidebar"
          >
            <el-icon><component :is="sidebarCollapsed ? Expand : Fold" /></el-icon>
          </el-button>
        </div>
      </el-card>

      <el-scrollbar class="aside-scroll">
        <el-menu
          ref="navMenuRef"
          :default-active="store.activeModule"
          :default-openeds="openSubMenus"
          :collapse="sidebarCollapsed"
          :collapse-transition="false"
          unique-opened
          background-color="transparent"
          :text-color="'var(--color-text-secondary)'"
          :active-text-color="'var(--el-color-primary)'"
          class="nav-menu"
          @select="onNavSelect"
        >
          <el-menu-item v-if="homeNavItem" index="home" :class="{ 'nav-item--current': store.activeModule === 'home' }">
            <el-icon><HomeFilled /></el-icon>
            <template #title>首页</template>
          </el-menu-item>

          <el-sub-menu v-if="translationNavItems.length" index="translation">
            <template #title>
              <el-icon><ChatLineRound /></el-icon>
              <span>翻译助手</span>
            </template>
            <el-menu-item
              v-for="item in translationNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="writingNavItems.length" index="writing">
            <template #title>
              <el-icon><Notebook /></el-icon>
              <span>写作系统</span>
            </template>
            <el-menu-item
              v-for="item in writingNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="musicNavItems.length" index="music">
            <template #title>
              <el-icon><Headset /></el-icon>
              <span>AI 音乐</span>
            </template>
            <el-menu-item
              v-for="item in musicNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="dramaNavItems.length" index="drama">
            <template #title>
              <el-icon><VideoCamera /></el-icon>
              <span>AI 漫剧</span>
            </template>
            <el-menu-item
              v-for="item in dramaNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="knowledgeNavItems.length" index="knowledge">
            <template #title>
              <el-icon><CollectionTag /></el-icon>
              <span>知识库</span>
            </template>
            <el-menu-item
              v-for="item in knowledgeNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="prototypeNavItems.length" index="prototype">
            <template #title>
              <el-icon><Monitor /></el-icon>
              <span>UI 原型</span>
            </template>
            <el-menu-item
              v-for="item in prototypeNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>

          <el-sub-menu v-if="systemNavItems.length" index="system">
            <template #title>
              <el-icon><Setting /></el-icon>
              <span>系统</span>
            </template>
            <el-menu-item
              v-for="item in systemNavItems"
              :key="item.key"
              :index="item.key"
              :class="{ 'nav-item--current': store.activeModule === item.key }"
            >
              <el-icon><component :is="item.icon" /></el-icon>
              <template #title>{{ item.label }}</template>
            </el-menu-item>
          </el-sub-menu>
        </el-menu>
      </el-scrollbar>

      <el-card shadow="never" class="user-card" :class="{ 'user-card--collapsed': sidebarCollapsed }">
        <div v-if="auth.user" class="user-chip">
          <el-avatar :size="36">{{ userInitial }}</el-avatar>
          <div v-show="!sidebarCollapsed" class="user-meta">
            <strong>
              {{ auth.user.nickName }}
              <el-tag v-if="isGuestUser" size="small" type="warning" class="guest-badge">游客</el-tag>
            </strong>
            <el-text size="small" truncated class="user-email">{{ auth.user.email }}</el-text>
          </div>
        </div>
        <div v-if="sidebarCollapsed" class="user-card__icon-actions">
          <el-button
            v-if="!isGuestUser"
            type="primary"
            plain
            circle
            class="logout-btn-icon"
            title="人脸绑定"
            @click="faceBindVisible = true"
          >
            <el-icon><Camera /></el-icon>
          </el-button>
          <el-button
            type="primary"
            plain
            circle
            class="logout-btn-icon"
            title="退出登录"
            @click="handleLogout"
          >
            <el-icon><SwitchButton /></el-icon>
          </el-button>
        </div>
        <div v-else class="user-card__actions">
          <el-button
            v-if="!isGuestUser"
            type="primary"
            plain
            class="logout-btn"
            @click="faceBindVisible = true"
          >
            人脸绑定
          </el-button>
          <el-button type="primary" plain class="logout-btn" @click="handleLogout">退出登录</el-button>
        </div>
      </el-card>
    </el-aside>

    <el-container class="main-wrap">
      <el-main class="main-panel" :class="{ 'main-panel--novel': store.activeModule === 'novel' || store.activeModule === 'writing-settings' }">
        <div class="page-content" :class="`page-content--${store.activeModule}`">
          <!-- 模块：首页 -->
          <HomeDashboard
            v-if="store.activeModule === 'home'"
            @navigate="onHomeNavigate"
          />

          <!-- 模块：实时翻译 -->
          <template v-else-if="store.activeModule === 'translate'">
            <el-header height="auto" class="topbar module-header">
              <el-row justify="space-between" align="middle" :gutter="16">
                <el-col :xs="24" :sm="14">
                  <p class="eyebrow">语音 · 文本 · 流式翻译</p>
                  <h2>实时翻译</h2>
                </el-col>
                <el-col :xs="24" :sm="10" class="toolbar-col">
                  <div class="model-badge">
                    <el-tag type="info" size="default">
                      翻译模型：{{ store.activeModelLabel || '加载中...' }}
                    </el-tag>
                    <el-text size="small" type="info">
                      在 系统 → AI 模型配置 中修改。翻译记忆向量仍使用本地 Ollama Embedding（与翻译模型无关）。
                    </el-text>
                  </div>
                </el-col>
              </el-row>
            </el-header>
        <section class="workspace">
          <CyberCard title="输入" class="panel-card input-card">
            <div class="panel-card__body">
            <div class="language-row">
              <span class="lang-label">源语言</span>
              <el-select v-model="store.sourceLang" style="width: 120px">
                <el-option label="English" value="en" />
                <el-option label="中文" value="zh" />
                <el-option label="日本語" value="ja" />
                <el-option label="한국어" value="ko" />
              </el-select>
              <span class="lang-label">目标语言</span>
              <el-select v-model="store.targetLang" style="width: 120px">
                <el-option label="中文" value="zh" />
                <el-option label="English" value="en" />
                <el-option label="日本語" value="ja" />
                <el-option label="한국어" value="ko" />
              </el-select>
            </div>

            <el-input
              v-model="store.sourceText"
              type="textarea"
              :rows="8"
              placeholder="输入或语音识别源文本..."
              class="source-textarea"
            />
            <WaveformVisualizer />

            <el-alert
              :title="store.isVoiceListening ? '正在录音...' : '语音输入待命中'"
              :type="store.isVoiceListening ? 'success' : 'info'"
              :closable="false"
              class="voice-status"
            >
              <template v-if="store.speechInterimText" #default>
                {{ store.speechInterimText }}
              </template>
            </el-alert>

            <div class="action-row">
              <CyberButton @click="toggleVoiceInput">{{ store.isVoiceListening ? '停止语音输入' : '点击语音输入' }}</CyberButton>
              <CyberButton @click="startTranslation">开始流式翻译</CyberButton>
              <CyberButton danger @click="store.resetOutput">清空输出</CyberButton>
            </div>
            </div>
          </CyberCard>

          <CyberCard title="译文输出" class="panel-card output-card">
            <div class="panel-card__body">
            <div class="stream-output" :class="{ streaming: store.isStreaming }">
              <el-empty v-if="!store.translatedText" description="等待翻译结果..." :image-size="64" />
              <p v-else>{{ store.translatedText }}</p>
            </div>

            <div class="metrics-bar">
              <div class="metric-item">
                <span class="metric-label">质量置信度</span>
                <strong class="metric-value">{{ Math.round(store.qualityScore * 100) }}%</strong>
              </div>
              <div class="metric-item">
                <span class="metric-label">语速</span>
                <strong class="metric-value">1.0x</strong>
              </div>
              <div class="metric-item">
                <span class="metric-label">音色</span>
                <strong class="metric-value">Default</strong>
              </div>
            </div>

            <div class="action-row action-row--footer">
              <CyberButton @click="speakTranslatedText">播放译文语音</CyberButton>
              <CyberButton plain @click="notifyDone">浏览器通知</CyberButton>
            </div>
            </div>
          </CyberCard>
        </section>

        <section class="bottom-grid">
          <CyberCard title="向量记忆库" class="panel-card scroll-card">
            <div class="panel-card__body panel-card__body--scroll">
              <div class="memory-toolbar">
                <span>根据当前输入检索历史相似译文</span>
                <CyberButton plain @click="store.loadSimilarTranslations">刷新记忆</CyberButton>
              </div>

              <el-skeleton v-if="store.isMemoryLoading" :rows="3" animated />
              <el-alert v-else-if="store.memoryError" :title="store.memoryError" type="error" show-icon :closable="false" />
              <el-empty v-else-if="store.memoryItems.length === 0" description="暂无相似记忆。完成几次翻译后可在这里召回历史译文。" />

              <el-card
                v-for="item in store.memoryItems"
                :key="item.recordId"
                shadow="hover"
                class="memory-item-card"
                @click="store.applyMemoryItem(item)"
              >
                <div class="memory-item">
                  <el-tag type="success" size="small">{{ Math.round(item.score * 100) }}%</el-tag>
                  <div class="memory-item__text">
                    <b>{{ item.sourceText }}</b>
                    <em>{{ item.translatedText }}</em>
                  </div>
                </div>
              </el-card>
            </div>
            </CyberCard>

            <CyberCard title="反馈与纠错" class="panel-card">
              <div class="panel-card__body">
              <el-input type="textarea" :rows="4" placeholder="手动纠错译文，提交后用于后续微调语料..." />
              <div class="action-row action-row--footer">
                <CyberButton>提交反馈</CyberButton>
                <CyberButton plain>导出平行语料</CyberButton>
              </div>
              </div>
            </CyberCard>
          </section>
          </template>

          <!-- 模块：翻译历史 -->
          <template v-else-if="store.activeModule === 'history'">
            <el-header height="auto" class="module-header">
              <p class="eyebrow">历史记录 · 检索 · 复用</p>
              <h2>翻译历史</h2>
            </el-header>
            <section class="module-panel">
            <CyberCard title="翻译历史" class="asset-card">
              <div class="history-filters">
                <el-input
                  v-model="store.historyKeyword"
                  placeholder="关键词搜索"
                  clearable
                  @keyup.enter="store.searchHistory"
                />
                <el-select v-model="store.historySourceLang" placeholder="源语言" clearable style="width: 130px">
                  <el-option label="English" value="en" />
                  <el-option label="中文" value="zh" />
                  <el-option label="日本語" value="ja" />
                  <el-option label="한국어" value="ko" />
                </el-select>
                <el-select v-model="store.historyTargetLang" placeholder="目标语言" clearable style="width: 130px">
                  <el-option label="中文" value="zh" />
                  <el-option label="English" value="en" />
                  <el-option label="日本語" value="ja" />
                  <el-option label="한국어" value="ko" />
                </el-select>
                <CyberButton @click="store.searchHistory">搜索</CyberButton>
              </div>

              <el-skeleton v-if="store.isHistoryLoading" :rows="4" animated />
              <el-alert v-else-if="store.historyError" :title="store.historyError" type="error" show-icon :closable="false" />
              <el-empty v-else-if="store.historyItems.length === 0" description="暂无翻译历史。" />

              <el-card
                v-for="item in store.historyItems"
                :key="item.id"
                shadow="hover"
                class="history-item-card"
                @click="store.applyHistoryItem(item)"
              >
                <div class="history-item__meta">
                  <el-tag size="small">{{ item.sourceLang }} → {{ item.targetLang }}</el-tag>
                  <el-tag size="small" type="info">{{ item.modelName }}</el-tag>
                  <el-button size="small" text type="primary" @click.stop="store.toggleFavorite(item)">
                    {{ item.isFavorite ? '取消收藏' : '收藏' }}
                  </el-button>
                  <em>{{ formatDate(item.createdAt) }}</em>
                </div>
                <p>{{ item.sourceText }}</p>
                <small>{{ item.translatedText }}</small>
              </el-card>

              <div class="history-pager">
                <el-pagination
                  v-model:current-page="store.historyPage"
                  :page-size="store.historyPageSize"
                  :total="store.historyTotal"
                  layout="prev, pager, next, total"
                  background
                  @current-change="store.loadHistory"
                />
              </div>
            </CyberCard>
            </section>
          </template>

          <!-- 模块：收藏夹 -->
          <template v-else-if="store.activeModule === 'favorites'">
            <el-header height="auto" class="module-header">
              <p class="eyebrow">精选译文 · 快速调用</p>
              <h2>收藏夹</h2>
            </el-header>
            <section class="module-panel">
            <CyberCard title="收藏夹" class="asset-card">
              <el-skeleton v-if="store.isFavoritesLoading" :rows="4" animated />
              <el-alert v-else-if="store.favoritesError" :title="store.favoritesError" type="error" show-icon :closable="false" />
              <el-empty v-else-if="store.favoriteItems.length === 0" description="暂无收藏译文。" />

              <el-card
                v-for="item in store.favoriteItems"
                :key="item.id"
                shadow="hover"
                class="history-item-card"
                @click="store.applyHistoryItem(item)"
              >
                <div class="history-item__meta">
                  <el-tag size="small">{{ item.sourceLang }} → {{ item.targetLang }}</el-tag>
                  <el-tag size="small" type="info">{{ item.modelName }}</el-tag>
                  <el-button size="small" text type="danger" @click.stop="store.toggleFavorite(item)">取消收藏</el-button>
                  <em>{{ formatDate(item.createdAt) }}</em>
                </div>
                <p>{{ item.sourceText }}</p>
                <small>{{ item.translatedText }}</small>
              </el-card>

              <div class="history-pager">
                <el-pagination
                  v-model:current-page="store.favoritePage"
                  :page-size="store.favoritePageSize"
                  :total="store.favoriteTotal"
                  layout="prev, pager, next, total"
                  background
                  @current-change="store.loadFavorites"
                />
              </div>
            </CyberCard>
            </section>
          </template>

          <!-- 模块：常用语 -->
          <template v-else-if="store.activeModule === 'phrases'">
            <el-header height="auto" class="module-header">
              <p class="eyebrow">短语库 · 标签 · 快捷输入</p>
              <h2>常用语</h2>
            </el-header>
            <section class="module-panel">
            <CyberCard title="常用语" class="asset-card">
              <div class="history-filters phrase-form">
                <el-input
                  v-model="store.phraseKeyword"
                  placeholder="搜索常用语/标签"
                  clearable
                  @keyup.enter="store.loadPhrases(1)"
                />
                <CyberButton @click="store.loadPhrases(1)">搜索</CyberButton>
                <CyberButton plain @click="store.createPhraseFromCurrent">保存当前文本为常用语</CyberButton>
              </div>
              <el-input
                v-model="store.phraseTags"
                class="phrase-tags"
                placeholder="保存当前文本时的标签，例如：商务,问候"
              />

              <el-skeleton v-if="store.isPhrasesLoading" :rows="4" animated />
              <el-alert v-else-if="store.phrasesError" :title="store.phrasesError" type="error" show-icon :closable="false" />
              <el-empty v-else-if="store.phraseItems.length === 0" description="暂无常用语。可先在上方输入源文本后保存。" />

              <el-card
                v-for="item in store.phraseItems"
                :key="item.id"
                shadow="hover"
                class="history-item-card"
                @click="store.applyPhrase(item)"
              >
                <div class="history-item__meta">
                  <el-tag size="small">{{ item.sourceLang }} → {{ item.targetLang }}</el-tag>
                  <el-tag size="small" type="info">{{ item.tags || '未标记' }}</el-tag>
                  <el-button size="small" text type="danger" @click.stop="store.removePhrase(item.id)">删除</el-button>
                  <em>{{ formatDate(item.createdAt) }}</em>
                </div>
                <p>{{ item.sourceText }}</p>
                <small>{{ item.translatedText || '暂无译文' }}</small>
              </el-card>

              <div class="history-pager">
                <el-pagination
                  v-model:current-page="store.phrasePage"
                  :page-size="store.phrasePageSize"
                  :total="store.phraseTotal"
                  layout="prev, pager, next, total"
                  background
                  @current-change="store.loadPhrases"
                />
              </div>
            </CyberCard>
            </section>
          </template>

          <!-- 模块：书本管理 -->
          <NovelBookManagement v-else-if="store.activeModule === 'novel-books'" />

          <!-- 模块：长中篇创作 -->
          <NovelWorkspace v-else-if="store.activeModule === 'novel'" />

          <!-- 模块：短篇创作 -->
          <ShortStoryWorkspace v-else-if="store.activeModule === 'short-story'" />

          <!-- 模块：短篇 SKILL -->
          <ShortStorySkillManagement v-else-if="store.activeModule === 'short-story-skills'" />

          <!-- 模块：短篇批量生产 -->
          <ShortStoryBatchWorkspace v-else-if="store.activeModule === 'short-story-batch'" />

          <!-- 模块：写作配置 -->
          <NovelWritingSettings v-else-if="store.activeModule === 'writing-settings'" />

          <!-- 模块：音乐 SKILL -->
          <MusicSkillManagement v-else-if="store.activeModule === 'music-skills'" />

          <!-- 模块：音乐 Provider -->
          <MusicProviderSettings v-else-if="store.activeModule === 'music-providers'" />

          <!-- 模块：音乐项目 -->
          <MusicProjectList
            v-else-if="store.activeModule === 'music-projects'"
            @open-studio="onOpenMusicStudio"
          />

          <!-- 模块：音乐工作台 -->
          <MusicWorkspace
            v-else-if="store.activeModule === 'music-studio'"
            :initial-project-id="musicStudioProjectId"
          />

          <!-- 模块：漫剧 SKILL -->
          <DramaSkillManagement v-else-if="store.activeModule === 'drama-skills'" />

          <!-- 模块：漫剧 Provider -->
          <DramaProviderSettings v-else-if="store.activeModule === 'drama-providers'" />

          <!-- 模块：漫剧项目 -->
          <DramaProjectList
            v-else-if="store.activeModule === 'drama-projects'"
            @open-studio="onOpenDramaStudio"
          />

          <!-- 模块：漫剧工作台 -->
          <DramaStudio
            v-else-if="store.activeModule === 'drama-studio'"
            :initial-project-id="dramaStudioProjectId"
          />

          <!-- 模块：知识资料 -->
          <KnowledgeAssetsWorkspace v-else-if="store.activeModule === 'knowledge-assets'" />
          <!-- 模块：知识库问答 -->
          <KnowledgeWorkspace v-else-if="store.activeModule === 'knowledge'" />

          <!-- 模块：UI 原型 -->
          <UiPrototypeStudio v-else-if="store.activeModule === 'ui-prototype'" />
          <PrototypeSkillManagement v-else-if="store.activeModule === 'prototype-skills'" />

          <!-- 模块：系统 · 用户管理 -->
          <UserManagement v-else-if="store.activeModule === 'system-users'" />

          <!-- 模块：系统 · 角色管理 -->
          <RoleManagement v-else-if="store.activeModule === 'system-roles'" />

          <!-- 模块：系统 · 权限清单 -->
          <PermissionManagement v-else-if="store.activeModule === 'system-permissions'" />

          <!-- 模块：系统 · 登录管理 -->
          <LoginSessionManagement v-else-if="store.activeModule === 'system-login-sessions'" />

          <!-- 模块：系统 · 操作日志 -->
          <OperationLogManagement v-else-if="store.activeModule === 'system-operation-logs'" />

          <!-- 模块：系统 · AI 模型配置 -->
          <AiModelSettings v-else-if="store.activeModule === 'system-ai-models'" />

          <!-- 模块：系统 · 外部 Agent -->
          <ExternalAgentStudio v-else-if="store.activeModule === 'external-agent'" />
          <ExternalAgentSettings v-else-if="store.activeModule === 'external-agent-settings'" />
        </div>
      </el-main>
    </el-container>

    <FaceBindDialog v-model="faceBindVisible" />
  </el-container>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import { useRouter } from 'vue-router';
import type { HubConnection } from '@microsoft/signalr';
import { ElMessage } from 'element-plus';
import type { MenuInstance } from 'element-plus';
import { APP_BRAND } from '../config/brand';
import {
  Camera,
  ChatLineRound,
  CollectionTag,
  Expand,
  Fold,
  Headset,
  HomeFilled,
  Monitor,
  Notebook,
  Setting,
  SwitchButton,
  VideoCamera
} from '@element-plus/icons-vue';
import FaceBindDialog from '../components/auth/FaceBindDialog.vue';
import CyberButton from '../components/CyberButton.vue';
import CyberCard from '../components/CyberCard.vue';
import WaveformVisualizer from '../components/WaveformVisualizer.vue';
import HomeDashboard from '../components/HomeDashboard.vue';
import NovelWorkspace from '../components/novel/NovelWorkspace.vue';
import ShortStoryWorkspace from '../components/novel/ShortStoryWorkspace.vue';
import ShortStorySkillManagement from '../components/novel/ShortStorySkillManagement.vue';
import ShortStoryBatchWorkspace from '../components/novel/ShortStoryBatchWorkspace.vue';
import NovelBookManagement from '../components/novel/NovelBookManagement.vue';
import NovelWritingSettings from '../components/novel/NovelWritingSettings.vue';
import UserManagement from '../components/system/UserManagement.vue';
import RoleManagement from '../components/system/RoleManagement.vue';
import PermissionManagement from '../components/system/PermissionManagement.vue';
import LoginSessionManagement from '../components/system/LoginSessionManagement.vue';
import OperationLogManagement from '../components/system/OperationLogManagement.vue';
import AiModelSettings from '../components/system/AiModelSettings.vue';
import ExternalAgentStudio from '../components/system/ExternalAgentStudio.vue';
import ExternalAgentSettings from '../components/system/ExternalAgentSettings.vue';
import MusicProjectList from '../components/music/MusicProjectList.vue';
import MusicSkillManagement from '../components/music/MusicSkillManagement.vue';
import MusicWorkspace from '../components/music/MusicWorkspace.vue';
import MusicProviderSettings from '../components/music/MusicProviderSettings.vue';
import DramaProjectList from '../components/drama/DramaProjectList.vue';
import DramaSkillManagement from '../components/drama/DramaSkillManagement.vue';
import DramaStudio from '../components/drama/DramaStudio.vue';
import DramaProviderSettings from '../components/drama/DramaProviderSettings.vue';
import KnowledgeWorkspace from '../components/knowledge/KnowledgeWorkspace.vue';
import KnowledgeAssetsWorkspace from '../components/knowledge/KnowledgeAssetsWorkspace.vue';
import UiPrototypeStudio from '../components/prototype/UiPrototypeStudio.vue';
import PrototypeSkillManagement from '../components/prototype/PrototypeSkillManagement.vue';
import { createTranslationHub } from '../api/translationHub';
import {
  canAccessModule,
  filterNavItems,
  resolveDefaultModule,
  type AppModuleKey
} from '../config/navConfig';
import { useAuthStore } from '../stores/auth';
import { useTranslationStore } from '../stores/translation';
import { useNovelStore } from '../stores/novel';

const SIDEBAR_COLLAPSED_KEY = 'peacetalk.sidebarCollapsed';

const auth = useAuthStore();
const router = useRouter();
const store = useTranslationStore();
const novelStore = useNovelStore();

const homeNavItem = computed(() => filterNavItems(auth.permissions, 'home')[0] ?? null);
const translationNavItems = computed(() => filterNavItems(auth.permissions, 'translation'));
const writingNavItems = computed(() => filterNavItems(auth.permissions, 'writing'));
const musicNavItems = computed(() => filterNavItems(auth.permissions, 'music'));
const dramaNavItems = computed(() => filterNavItems(auth.permissions, 'drama'));
const knowledgeNavItems = computed(() => filterNavItems(auth.permissions, 'knowledge'));
const prototypeNavItems = computed(() => filterNavItems(auth.permissions, 'prototype'));
const systemNavItems = computed(() => filterNavItems(auth.permissions, 'system'));
const musicStudioProjectId = ref<string | null>(null);
const dramaStudioProjectId = ref<string | null>(null);

const defaultOpenSubMenus = computed(() => {
  const module = store.activeModule;
  if (module === 'home') return [];
  if (writingNavItems.value.some(item => item.key === module)) return ['writing'];
  if (translationNavItems.value.some(item => item.key === module)) return ['translation'];
  if (musicNavItems.value.some(item => item.key === module)) return ['music'];
  if (dramaNavItems.value.some(item => item.key === module)) return ['drama'];
  if (knowledgeNavItems.value.some(item => item.key === module)) return ['knowledge'];
  if (prototypeNavItems.value.some(item => item.key === module)) return ['prototype'];
  if (systemNavItems.value.some(item => item.key === module)) return ['system'];
  return [];
});

/** 仅展开当前模块所属分组（配合 unique-opened 手风琴） */
const openSubMenus = computed(() => defaultOpenSubMenus.value);

const navMenuRef = ref<MenuInstance>();

function syncNavMenuState() {
  const menu = navMenuRef.value;
  if (!menu) return;
  const keep = new Set(defaultOpenSubMenus.value);
  for (const group of ['translation', 'writing', 'music', 'drama', 'knowledge', 'prototype', 'system']) {
    if (keep.has(group)) menu.open(group);
    else menu.close?.(group);
  }
}

function ensureActiveModule() {
  if (canAccessModule(store.activeModule, auth.permissions)) return;
  const next = resolveDefaultModule(auth.permissions);
  if (next) store.activeModule = next;
}

const sidebarCollapsed = ref(localStorage.getItem(SIDEBAR_COLLAPSED_KEY) !== '0');
const sidebarWidth = computed(() => (sidebarCollapsed.value ? 72 : 240));
const faceBindVisible = ref(false);
const userInitial = computed(() => auth.user?.nickName?.slice(0, 1)?.toUpperCase() ?? 'U');
const isGuestUser = computed(
  () =>
    Boolean(auth.user?.isGuest)
    || auth.roles.includes('Guest')
    || auth.user?.role === 'Guest'
);
const speechRecognition = shallowRef<any | null>(null);
const translationHub = shallowRef<HubConnection | null>(null);
let speechFinalBuffer = '';
let autoTranslateTimer: number | undefined;

function toggleSidebar() {
  sidebarCollapsed.value = !sidebarCollapsed.value;
  localStorage.setItem(SIDEBAR_COLLAPSED_KEY, sidebarCollapsed.value ? '1' : '0');
}

function onOpenMusicStudio(projectId: string) {
  musicStudioProjectId.value = projectId;
  store.activeModule = 'music-studio';
  syncNavMenuState();
}

function onOpenDramaStudio(projectId: string) {
  dramaStudioProjectId.value = projectId;
  store.activeModule = 'drama-studio';
  syncNavMenuState();
}

async function onNavSelect(index: string) {
  const module = index as AppModuleKey;
  if (!canAccessModule(module, auth.permissions)) {
    ElMessage.warning('无权访问该功能');
    return;
  }

  store.activeModule = module;
  syncNavMenuState();

  if (module === 'history') {
    await store.loadHistory(1);
  } else if (module === 'favorites') {
    await store.loadFavorites(1);
  } else if (module === 'phrases') {
    await store.loadPhrases(1);
  } else if (module === 'novel' || module === 'novel-books') {
    await novelStore.loadProjects();
  }
}

async function onHomeNavigate(module: AppModuleKey) {
  await onNavSelect(module);
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit'
  }).format(new Date(value));
}

function handleLogout() {
  stopVoiceInput(false);
  void stopTranslationHub();
  auth.logout();
  void router.push({ name: 'login' });
}

async function stopTranslationHub() {
  const hub = translationHub.value;
  if (!hub) return;
  translationHub.value = null;
  try {
    await hub.stop();
  } catch {
    /* ignore disconnect errors */
  }
}

async function startTranslation() {
  if (!store.sourceText.trim() || store.isStreaming) {
    return;
  }

  await stopTranslationHub();
  store.resetOutput();
  store.isStreaming = true;
  const hub = createTranslationHub();
  translationHub.value = hub;

  hub.on('TranslationChunk', (payload: { text: string }) => {
    store.translatedText += payload.text;
  });

  hub.on('TranslationCompleted', async () => {
    store.isStreaming = false;
    store.connectionStatus = '在线';
    store.qualityScore = 0.91;
    await stopTranslationHub();
    await store.loadSimilarTranslations();
    await store.loadHistory(store.historyPage);
    notifyDone();
  });

  hub.on('TranslationFailed', async (error: { message: string }) => {
    store.isStreaming = false;
    store.translatedText += `\n[错误] ${error.message}`;
    await stopTranslationHub();
  });

  try {
    await hub.start();
    store.connectionStatus = '在线';
    await hub.invoke('StartTranslation', {
      sourceText: store.sourceText,
      sourceLang: store.sourceLang,
      targetLang: store.targetLang,
      // 仅本地 Ollama 需要传模型名；远程走 ModelProvider 配置
      modelName: store.modelName || undefined
    });
  } catch (error) {
    store.isStreaming = false;
    store.translatedText += `\n[错误] ${error instanceof Error ? error.message : '连接失败'}`;
    await stopTranslationHub();
  }
}

async function toggleVoiceInput() {
  if (store.isVoiceListening) {
    stopVoiceInput();
    return;
  }

  await startVoiceInput();
}

async function startVoiceInput() {
  const SpeechRecognitionCtor = window.SpeechRecognition ?? window.webkitSpeechRecognition;
  if (!SpeechRecognitionCtor) {
    store.sourceText = '当前浏览器不支持 Web Speech API，请改用文本输入。';
    return;
  }

  stopVoiceInput(false);
  speechFinalBuffer = '';
  store.resetOutput();
  store.updateSpeechText('', '');

  const recognition = new SpeechRecognitionCtor();
  recognition.lang = getSpeechLang();
  recognition.continuous = true;
  recognition.interimResults = true;
  recognition.maxAlternatives = 1;

  recognition.onstart = () => {
    store.setVoiceListening(true);
    store.connectionStatus = '语音在线';
  };

  recognition.onresult = (event: SpeechRecognitionEvent) => {
    let interimText = '';
    let hasNewFinalText = false;

    for (let index = event.resultIndex; index < event.results.length; index += 1) {
      const result = event.results[index];
      const text = result[0]?.transcript ?? '';
      if (result.isFinal) {
        speechFinalBuffer += text;
        hasNewFinalText = true;
      } else {
        interimText += text;
      }
    }

    store.updateSpeechText(speechFinalBuffer, interimText);

    if (hasNewFinalText) {
      scheduleSpeechTranslation();
    }
  };

  recognition.onerror = (event: SpeechRecognitionErrorEvent) => {
    store.connectionStatus = `语音 ${event.error}`;
    store.setVoiceListening(false);
  };

  recognition.onend = () => {
    store.setVoiceListening(false);
    if (store.sourceText.trim()) {
      scheduleSpeechTranslation(150);
    }
  };

  speechRecognition.value = recognition;
  recognition.start();
}

function stopVoiceInput(runFinalTranslation = true) {
  if (autoTranslateTimer) {
    window.clearTimeout(autoTranslateTimer);
    autoTranslateTimer = undefined;
  }

  if (speechRecognition.value) {
    speechRecognition.value.onend = null;
    speechRecognition.value.stop();
    speechRecognition.value = null;
  }

  store.setVoiceListening(false);
  store.connectionStatus = '在线';

  if (runFinalTranslation && store.sourceText.trim()) {
    void startTranslation();
  }
}

function scheduleSpeechTranslation(delay = 700) {
  if (autoTranslateTimer) {
    window.clearTimeout(autoTranslateTimer);
  }

  autoTranslateTimer = window.setTimeout(() => {
    autoTranslateTimer = undefined;
    if (store.sourceText.trim() && !store.isStreaming) {
      void startTranslation();
    }
  }, delay);
}

function getSpeechLang() {
  const map: Record<string, string> = {
    zh: 'zh-CN',
    en: 'en-US',
    ja: 'ja-JP',
    ko: 'ko-KR'
  };
  return map[store.sourceLang] ?? store.sourceLang;
}

function speakTranslatedText() {
  if (!store.translatedText) return;
  const utterance = new SpeechSynthesisUtterance(store.translatedText);
  utterance.lang = store.targetLang === 'zh' ? 'zh-CN' : store.targetLang;
  utterance.rate = 1;
  speechSynthesis.speak(utterance);
}

function notifyDone() {
  if (Notification.permission === 'granted') {
    new Notification(APP_BRAND.name, { body: '翻译任务已完成。' });
  } else if (Notification.permission !== 'denied') {
    Notification.requestPermission();
  }
}

onMounted(() => {
  ensureActiveModule();
  void store.loadActiveTranslationModel();
  void store.loadSimilarTranslations();
  void store.loadHistory(1);
  void store.loadFavorites(1);
  void store.loadPhrases(1);
});

watch(() => auth.permissions, () => ensureActiveModule(), { deep: true });

watch(() => store.activeModule, () => {
  syncNavMenuState();
}, { immediate: true });

onBeforeUnmount(() => {
  stopVoiceInput(false);
  void stopTranslationHub();
});
</script>

<style scoped>
.model-badge {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 4px;
}

.nav-menu {
  border-right: none;
  background: transparent;
  margin-bottom: 12px;
}

.nav-menu :deep(.el-menu-item),
.nav-menu :deep(.el-sub-menu__title) {
  position: relative;
  border-radius: var(--radius-sm);
  margin-bottom: 2px;
}

.nav-menu :deep(.el-menu-item.is-active),
.nav-menu :deep(.el-menu-item.nav-item--current) {
  background: color-mix(in srgb, var(--el-color-primary) 14%, transparent) !important;
  color: var(--el-color-primary) !important;
  font-weight: 600;
}

.nav-menu :deep(.el-menu-item.is-active::before),
.nav-menu :deep(.el-menu-item.nav-item--current::before) {
  content: '';
  position: absolute;
  left: 4px;
  top: 8px;
  bottom: 8px;
  width: 3px;
  border-radius: 2px;
  background: var(--el-color-primary);
}

.nav-menu :deep(.el-menu-item.is-active .el-icon),
.nav-menu :deep(.el-menu-item.nav-item--current .el-icon) {
  color: var(--el-color-primary);
}

.nav-menu :deep(.el-sub-menu.is-active > .el-sub-menu__title) {
  color: var(--el-color-primary);
  font-weight: 600;
}

.nav-menu :deep(.el-menu-item:hover),
.nav-menu :deep(.el-sub-menu__title:hover) {
  background: color-mix(in srgb, var(--el-color-primary) 8%, transparent);
}

.brand {
  display: flex;
  gap: 12px;
  align-items: center;
  width: 100%;
}

.brand-text {
  flex: 1;
  min-width: 0;
}

.collapse-btn {
  margin-left: auto;
  flex-shrink: 0;
}

.app-aside--collapsed .brand {
  flex-direction: column;
  justify-content: center;
  align-items: center;
  gap: 4px;
  flex-wrap: nowrap;
}

.app-aside--collapsed .brand-avatar {
  flex-shrink: 0;
  overflow: visible;
}

.app-aside--collapsed .collapse-btn {
  margin-left: 0;
  padding: 4px;
  height: 28px;
  width: 28px;
}

.nav-menu:not(.el-menu--collapse) {
  width: 100%;
}

.user-card--collapsed :deep(.el-card__body) {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 10px 8px;
}

.user-card--collapsed .user-chip {
  margin-bottom: 0;
  justify-content: center;
}

.logout-btn-icon {
  margin: 0;
}

.user-card__actions {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.user-card__icon-actions {
  display: flex;
  flex-direction: column;
  gap: 8px;
  align-items: center;
}

.module-header h2 {
  margin: 0;
  font-size: 24px;
  font-weight: 600;
}

.brand-text h1 {
  margin: 0;
  font-size: 16px;
  font-weight: 600;
}

.brand-text p {
  margin: 4px 0 0;
  color: var(--color-text-muted);
  font-size: 12px;
}

.brand-avatar {
  background: var(--el-color-primary);
  color: #fff;
  font-weight: 700;
  font-size: 14px;
}

.user-chip {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 12px;
}

.user-meta {
  min-width: 0;
  flex: 1;
}

.user-meta strong {
  display: block;
  font-size: 13px;
}

.guest-badge {
  margin-left: 6px;
  vertical-align: middle;
}

.user-email {
  display: block;
  max-width: 140px;
}

.logout-btn {
  width: 100%;
}

.toolbar-col {
  display: flex;
  justify-content: flex-end;
}

.model-select {
  width: 100%;
  max-width: 180px;
}

.lang-label {
  color: var(--color-text-secondary);
  font-size: 13px;
}

.source-textarea {
  flex: 1;
  min-height: 120px;
  margin: 12px 0;
}

.source-textarea :deep(.el-textarea__inner) {
  min-height: 120px;
}

.voice-status {
  margin-bottom: 12px;
  flex-shrink: 0;
}

.metrics-bar {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 10px;
  flex-shrink: 0;
}

.metric-item {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
  padding: 10px 12px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
}

.metric-label {
  font-size: 13px;
  color: var(--color-text-secondary);
  white-space: nowrap;
}

.metric-value {
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text);
}

.action-row--footer {
  flex-shrink: 0;
  margin-top: auto;
}

.panel-card {
  height: 100%;
  min-height: 0;
}

.panel-card :deep(.el-card__body) {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.panel-card__body {
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 0;
}

.panel-card__body--scroll {
  overflow-y: auto;
  scrollbar-gutter: stable;
}

.output-card .stream-output {
  flex: 1;
  min-height: 80px;
  margin-bottom: 12px;
}

.memory-item-card,
.history-item-card {
  margin-bottom: 8px;
  cursor: pointer;
}

.memory-item-card :deep(.el-card__body),
.history-item-card :deep(.el-card__body) {
  padding: 12px;
}

.memory-item {
  display: flex;
  gap: 12px;
  align-items: flex-start;
}

.memory-item__text {
  display: grid;
  gap: 4px;
  flex: 1;
}

.memory-item__text b {
  color: var(--color-text);
  font-weight: 600;
}

.memory-item__text em {
  color: var(--color-text-secondary);
  font-style: normal;
}

.history-item__meta {
  display: flex;
  gap: 8px;
  align-items: center;
  flex-wrap: wrap;
  margin-bottom: 6px;
  font-size: 12px;
}

.history-item__meta em {
  margin-left: auto;
  color: var(--color-text-muted);
  font-style: normal;
}

.history-item-card p {
  margin: 0;
  color: var(--color-text);
  line-height: 1.6;
}

.history-item-card small {
  color: var(--color-text-secondary);
  line-height: 1.6;
}

.history-pager {
  display: flex;
  justify-content: flex-end;
  margin-top: 12px;
}

.phrase-tags {
  margin-bottom: 12px;
}
</style>
