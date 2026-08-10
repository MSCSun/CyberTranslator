<template>
  <div class="login-page">
    <div class="login-atmosphere" aria-hidden="true">
      <div class="login-atmosphere__wash" />
      <div class="login-atmosphere__grid" />
      <div class="login-atmosphere__orb login-atmosphere__orb--a" />
      <div class="login-atmosphere__orb login-atmosphere__orb--b" />
    </div>

    <div class="login-shell">
      <section class="login-hero" aria-labelledby="login-brand-title">
        <div class="login-hero__brand">
          <div class="login-hero__mark" aria-hidden="true">{{ APP_BRAND.mark }}</div>
          <div class="login-hero__titles">
            <p class="login-hero__eyebrow">AI Creative Workbench</p>
            <h1 id="login-brand-title">{{ APP_BRAND.name }}</h1>
          </div>
        </div>

        <p class="login-hero__tagline">{{ APP_BRAND.tagline }}</p>
        <p class="login-hero__blurb">{{ APP_BRAND.blurb }}</p>

        <ul class="login-hero__capabilities">
          <li v-for="(item, index) in APP_CAPABILITIES" :key="item.key" class="capability">
            <span class="capability__index" aria-hidden="true">{{ String(index + 1).padStart(2, '0') }}</span>
            <div class="capability__body">
              <h3>{{ item.title }}</h3>
              <p>{{ item.detail }}</p>
            </div>
          </li>
        </ul>

        <p class="login-hero__foot">与侧栏模块一致：翻译 · 写作 · 知识 · 音乐 · 漫剧 · 原型</p>
      </section>

      <section class="login-panel">
        <el-card shadow="never" class="login-card">
          <div class="login-card__header">
            <h2>{{ cardTitle }}</h2>
            <p>{{ cardSubtitle }}</p>
          </div>

          <el-form class="login-form" label-position="top" @submit.prevent="handleSubmit">
            <el-form-item v-if="mode === 'register'" label="昵称">
              <el-input
                v-model="nickName"
                autocomplete="nickname"
                placeholder="请输入昵称"
                clearable
              />
            </el-form-item>

            <el-form-item label="邮箱">
              <el-input
                v-model="email"
                type="email"
                autocomplete="username"
                placeholder="name@example.com"
                clearable
              />
            </el-form-item>

            <el-form-item v-if="mode === 'forgot' && resetStep === 'reset'" label="验证码">
              <el-input
                v-model="resetCode"
                maxlength="6"
                autocomplete="one-time-code"
                placeholder="6 位验证码"
                clearable
              />
            </el-form-item>

            <el-form-item
              v-if="mode === 'login' || mode === 'register' || (mode === 'forgot' && resetStep === 'reset')"
              :label="mode === 'forgot' ? '新密码' : '密码'"
            >
              <el-input
                v-model="password"
                type="password"
                :autocomplete="mode === 'forgot' ? 'new-password' : 'current-password'"
                :placeholder="mode === 'forgot' ? '请输入新密码' : '请输入密码'"
                show-password
              />
              <p v-if="mode === 'register' || mode === 'forgot'" class="field-hint">
                至少 8 位，含大小写字母、数字与特殊字符
              </p>
            </el-form-item>

            <el-form-item v-if="mode === 'forgot' && resetStep === 'reset'" label="确认新密码">
              <el-input
                v-model="confirmPassword"
                type="password"
                autocomplete="new-password"
                placeholder="再次输入新密码"
                show-password
              />
            </el-form-item>

            <el-form-item v-if="mode === 'login'">
              <div class="login-form__row">
                <el-checkbox v-model="rememberMe">记住登录状态</el-checkbox>
                <el-link type="primary" :underline="false" @click="switchMode('forgot')">忘记密码？</el-link>
              </div>
            </el-form-item>

            <el-alert
              v-if="infoMessage"
              :title="infoMessage"
              type="success"
              show-icon
              :closable="false"
              class="login-error"
            />

            <el-alert
              v-if="devCode"
              :title="`开发验证码：${devCode}`"
              type="warning"
              show-icon
              :closable="false"
              class="login-error"
            />

            <el-alert
              v-if="errorMessage && !faceOpen"
              :title="errorMessage"
              type="error"
              show-icon
              :closable="false"
              class="login-error"
            />

            <el-button
              type="primary"
              native-type="submit"
              class="login-submit"
              :loading="isSubmitting"
            >
              {{ submitLabel }}
            </el-button>

            <el-button
              v-if="mode === 'login'"
              type="default"
              native-type="button"
              class="login-guest"
              :disabled="isSubmitting || isGuestSubmitting"
              @click="openFaceLogin"
            >
              人脸登录
            </el-button>

            <el-button
              v-if="mode === 'login' && guestEnabled"
              type="default"
              native-type="button"
              class="login-guest"
              :loading="isGuestSubmitting"
              :disabled="isSubmitting"
              @click="handleGuestLogin"
            >
              游客登录
            </el-button>
          </el-form>

          <p class="login-switch">
            <template v-if="mode === 'login'">
              还没有账号？
              <el-link type="primary" :underline="false" @click="switchMode('register')">立即注册</el-link>
            </template>
            <template v-else-if="mode === 'register'">
              已有账号？
              <el-link type="primary" :underline="false" @click="switchMode('login')">返回登录</el-link>
            </template>
            <template v-else>
              想起密码了？
              <el-link type="primary" :underline="false" @click="switchMode('login')">返回登录</el-link>
              <template v-if="resetStep === 'reset'">
                ·
                <el-link type="primary" :underline="false" @click="backToRequestCode">重新获取验证码</el-link>
              </template>
            </template>
          </p>
        </el-card>
      </section>
    </div>

    <el-dialog
      v-model="faceOpen"
      title="人脸登录"
      width="70vw"
      align-center
      destroy-on-close
      append-to-body
      :close-on-click-modal="false"
      class="face-login-dialog"
      @closed="onFaceDialogClosed"
    >
      <div class="face-login-panel">
        <p class="face-login-panel__lead">对准摄像头后将自动识别登录，也可点「立即识别」</p>
        <FaceCapture
          v-if="faceOpen"
          auto
          fill-height
          :busy="isSubmitting"
          action-label="人脸登录"
          @capture="handleFaceCapture"
          @error="onFaceError"
        />
        <div class="face-login-panel__meta">
          <el-checkbox v-model="rememberMe" class="face-remember">记住登录状态</el-checkbox>
          <el-alert
            v-if="faceHint"
            :title="faceHint"
            type="info"
            show-icon
            :closable="false"
            class="login-error"
          />
          <el-alert
            v-if="errorMessage"
            :title="errorMessage"
            type="error"
            show-icon
            :closable="false"
            class="login-error"
          />
        </div>
      </div>
      <template #footer>
        <el-button :disabled="isSubmitting" @click="faceOpen = false">返回密码登录</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { getErrorMessage } from '../api/http';
import { getPublicGuestAccess } from '../api/rbac';
import FaceCapture from '../components/auth/FaceCapture.vue';
import { APP_BRAND, APP_CAPABILITIES } from '../config/brand';
import { useAuthStore, validateEmail, validatePassword } from '../stores/auth';

type LoginMode = 'login' | 'register' | 'forgot';

const auth = useAuthStore();
const router = useRouter();
const route = useRoute();

const mode = ref<LoginMode>('login');
const resetStep = ref<'request' | 'reset'>('request');
const email = ref('');
const password = ref('');
const confirmPassword = ref('');
const resetCode = ref('');
const nickName = ref('');
const rememberMe = ref(auth.rememberMe);
const errorMessage = ref('');
const infoMessage = ref('');
const devCode = ref('');
const isSubmitting = ref(false);
const isGuestSubmitting = ref(false);
const guestEnabled = ref(false);
const faceOpen = ref(false);
const faceHint = ref('对准摄像头即可自动登录，无需点击');

onMounted(async () => {
  try {
    const access = await getPublicGuestAccess();
    guestEnabled.value = access.enabled;
  } catch {
    guestEnabled.value = false;
  }
});

async function handleGuestLogin() {
  errorMessage.value = '';
  infoMessage.value = '';
  isGuestSubmitting.value = true;
  try {
    await auth.guestLogin();
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/';
    await router.replace(redirect);
  } catch (e) {
    errorMessage.value = getErrorMessage(e, '游客登录失败');
    guestEnabled.value = false;
    try {
      const access = await getPublicGuestAccess();
      guestEnabled.value = access.enabled;
    } catch {
      /* keep hidden */
    }
  } finally {
    isGuestSubmitting.value = false;
  }
}

function onFaceError(message: string) {
  errorMessage.value = message;
}

function openFaceLogin() {
  errorMessage.value = '';
  faceHint.value = '对准摄像头即可自动登录，无需点击';
  faceOpen.value = true;
}

function onFaceDialogClosed() {
  faceOpen.value = false;
  if (!auth.isAuthenticated) {
    errorMessage.value = '';
    faceHint.value = '对准摄像头即可自动登录，无需点击';
  }
}

function isSoftFaceFailure(message: string) {
  return /未检测|不够清晰|多张人脸|画面不清晰|过暗|未匹配|尚无人脸/.test(message);
}

async function handleFaceCapture(imageBase64: string) {
  if (isSubmitting.value) {
    return;
  }
  errorMessage.value = '';
  infoMessage.value = '';
  isSubmitting.value = true;
  try {
    await auth.faceLogin(imageBase64, rememberMe.value);
    faceOpen.value = false;
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/';
    await router.replace(redirect);
  } catch (e) {
    const message = getErrorMessage(e, '人脸登录失败');
    if (isSoftFaceFailure(message)) {
      faceHint.value = message;
      errorMessage.value = '';
    } else {
      errorMessage.value = message;
    }
  } finally {
    isSubmitting.value = false;
  }
}

const cardTitle = computed(() => {
  if (mode.value === 'register') return '创建 PeaceTalk 账号';
  if (mode.value === 'forgot') return '重置密码';
  return '登录 PeaceTalk';
});

const cardSubtitle = computed(() => {
  if (mode.value === 'register') {
    return '注册后即可使用翻译、写作、知识库与多模态创作能力';
  }
  if (mode.value === 'forgot') {
    return resetStep.value === 'request'
      ? '输入注册邮箱，获取重置验证码'
      : '输入验证码并设置新密码';
  }
  return `继续你的${APP_BRAND.shortTagline}工作`;
});

const submitLabel = computed(() => {
  if (mode.value === 'register') return '注册并进入工作台';
  if (mode.value === 'forgot') {
    return resetStep.value === 'request' ? '获取验证码' : '重置密码';
  }
  return '进入工作台';
});

function switchMode(next: LoginMode) {
  mode.value = next;
  errorMessage.value = '';
  infoMessage.value = '';
  faceOpen.value = false;
  devCode.value = '';
  password.value = '';
  confirmPassword.value = '';
  resetCode.value = '';
  if (next === 'forgot') {
    resetStep.value = 'request';
  }
}

function backToRequestCode() {
  resetStep.value = 'request';
  resetCode.value = '';
  password.value = '';
  confirmPassword.value = '';
  errorMessage.value = '';
  infoMessage.value = '';
  devCode.value = '';
}

function validateForm() {
  const trimmedEmail = email.value.trim();
  if (!validateEmail(trimmedEmail)) {
    errorMessage.value = '请输入有效的邮箱地址';
    return false;
  }

  if (mode.value === 'register') {
    const passwordError = validatePassword(password.value);
    if (passwordError) {
      errorMessage.value = passwordError;
      return false;
    }
  } else if (mode.value === 'login') {
    if (!password.value) {
      errorMessage.value = '请输入密码';
      return false;
    }
  } else if (mode.value === 'forgot' && resetStep.value === 'reset') {
    if (!resetCode.value.trim()) {
      errorMessage.value = '请输入验证码';
      return false;
    }
    const passwordError = validatePassword(password.value);
    if (passwordError) {
      errorMessage.value = passwordError;
      return false;
    }
    if (password.value !== confirmPassword.value) {
      errorMessage.value = '两次输入的密码不一致';
      return false;
    }
  }

  return true;
}

async function handleSubmit() {
  errorMessage.value = '';
  infoMessage.value = '';
  if (!validateForm()) {
    return;
  }

  isSubmitting.value = true;

  try {
    const trimmedEmail = email.value.trim();
    if (mode.value === 'login') {
      await auth.login(trimmedEmail, password.value, rememberMe.value);
      const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/';
      await router.replace(redirect);
      return;
    }

    if (mode.value === 'register') {
      await auth.register(trimmedEmail, password.value, nickName.value.trim() || '用户', rememberMe.value);
      const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/';
      await router.replace(redirect);
      return;
    }

    if (resetStep.value === 'request') {
      const result = await auth.forgotPassword(trimmedEmail);
      infoMessage.value = result.message;
      devCode.value = result.devCode ?? '';
      resetStep.value = 'reset';
      if (result.devCode) {
        resetCode.value = result.devCode;
      }
      return;
    }

    await auth.resetPassword(trimmedEmail, resetCode.value.trim(), password.value);
    infoMessage.value = '密码已重置，请使用新密码登录';
    devCode.value = '';
    password.value = '';
    confirmPassword.value = '';
    resetCode.value = '';
    mode.value = 'login';
    resetStep.value = 'request';
  } catch (error) {
    const fallback =
      mode.value === 'login' ? '登录失败' : mode.value === 'register' ? '注册失败' : '操作失败';
    errorMessage.value = getErrorMessage(error, fallback);
  } finally {
    isSubmitting.value = false;
  }
}
</script>

<style scoped>
@import url('https://fonts.googleapis.com/css2?family=Syne:wght@600;700;800&family=Source+Sans+3:wght@400;500;600;700&display=swap');

.login-page {
  --login-ink: #15201c;
  --login-ink-soft: #2a3b34;
  --login-mist: #e8f0ec;
  --login-paper: rgba(255, 255, 255, 0.88);
  --login-accent: #0f766e;
  --login-accent-deep: #0b5f59;
  --login-line: rgba(21, 32, 28, 0.12);
  --login-display: 'Syne', 'Segoe UI', sans-serif;
  --login-body: 'Source Sans 3', 'PingFang SC', 'Microsoft YaHei', sans-serif;

  position: relative;
  isolation: isolate;
  min-height: 100vh;
  min-height: 100dvh;
  overflow: auto;
  font-family: var(--login-body);
  color: var(--login-ink);
  background: var(--login-mist);
}

.login-atmosphere {
  position: absolute;
  inset: 0;
  z-index: 0;
  overflow: hidden;
  pointer-events: none;
}

.login-atmosphere__wash {
  position: absolute;
  inset: 0;
  background:
    radial-gradient(ellipse 70% 55% at 12% 18%, rgba(15, 118, 110, 0.22), transparent 58%),
    radial-gradient(ellipse 55% 45% at 88% 82%, rgba(30, 64, 55, 0.16), transparent 60%),
    linear-gradient(145deg, #f3f7f5 0%, #dde8e3 48%, #d2e0db 100%);
}

.login-atmosphere__grid {
  position: absolute;
  inset: 0;
  opacity: 0.35;
  background-image:
    linear-gradient(rgba(21, 32, 28, 0.05) 1px, transparent 1px),
    linear-gradient(90deg, rgba(21, 32, 28, 0.05) 1px, transparent 1px);
  background-size: 48px 48px;
  mask-image: radial-gradient(ellipse 70% 70% at 40% 40%, #000 20%, transparent 75%);
}

.login-atmosphere__orb {
  position: absolute;
  border-radius: 50%;
  filter: blur(8px);
  animation: login-float 12s ease-in-out infinite;
}

.login-atmosphere__orb--a {
  width: 280px;
  height: 280px;
  top: -60px;
  right: 8%;
  background: radial-gradient(circle, rgba(15, 118, 110, 0.28), transparent 70%);
}

.login-atmosphere__orb--b {
  width: 360px;
  height: 360px;
  left: -80px;
  bottom: -100px;
  background: radial-gradient(circle, rgba(42, 59, 52, 0.18), transparent 70%);
  animation-delay: -4s;
}

@keyframes login-float {
  0%,
  100% {
    transform: translate3d(0, 0, 0);
  }
  50% {
    transform: translate3d(12px, -18px, 0);
  }
}

.login-shell {
  position: relative;
  z-index: 1;
  width: min(1120px, calc(100% - 40px));
  margin: 0 auto;
  min-height: 100vh;
  min-height: 100dvh;
  display: grid;
  grid-template-columns: minmax(0, 1.15fr) minmax(320px, 420px);
  gap: clamp(28px, 4vw, 56px);
  align-items: center;
  padding: clamp(28px, 5vh, 56px) 0;
}

.login-hero__brand {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-bottom: 22px;
  animation: login-rise 0.7s ease both;
}

.login-hero__mark {
  width: 64px;
  height: 64px;
  border-radius: 16px;
  display: grid;
  place-items: center;
  font-family: var(--login-display);
  font-weight: 800;
  font-size: 22px;
  letter-spacing: 0.04em;
  color: #f4faf8;
  background:
    linear-gradient(145deg, var(--login-accent) 0%, var(--login-ink) 100%);
  box-shadow: 0 14px 28px rgba(15, 118, 110, 0.28);
}

.login-hero__eyebrow {
  margin: 0 0 4px;
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--login-accent-deep);
}

.login-hero__titles h1 {
  margin: 0;
  font-family: var(--login-display);
  font-size: clamp(2.4rem, 4.2vw, 3.4rem);
  font-weight: 800;
  line-height: 1.05;
  letter-spacing: -0.03em;
  color: var(--login-ink);
}

.login-hero__tagline {
  margin: 0 0 12px;
  max-width: 34rem;
  font-family: var(--login-display);
  font-size: clamp(1.15rem, 2vw, 1.45rem);
  font-weight: 600;
  line-height: 1.4;
  color: var(--login-ink-soft);
  animation: login-rise 0.75s ease 0.06s both;
}

.login-hero__blurb {
  margin: 0 0 28px;
  max-width: 36rem;
  font-size: 15px;
  line-height: 1.7;
  color: rgba(21, 32, 28, 0.78);
  animation: login-rise 0.75s ease 0.12s both;
}

.login-hero__capabilities {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 10px;
  animation: login-rise 0.8s ease 0.18s both;
}

.capability {
  display: grid;
  grid-template-columns: 40px 1fr;
  gap: 12px;
  align-items: start;
  padding: 12px 14px;
  border: 1px solid var(--login-line);
  border-radius: 14px;
  background: rgba(255, 255, 255, 0.45);
  backdrop-filter: blur(8px);
  transition: border-color 0.2s ease, transform 0.2s ease, background 0.2s ease;
}

.capability:hover {
  border-color: rgba(15, 118, 110, 0.35);
  background: rgba(255, 255, 255, 0.7);
  transform: translateX(4px);
}

.capability__index {
  width: 40px;
  height: 40px;
  border-radius: 12px;
  display: grid;
  place-items: center;
  font-family: var(--login-display);
  font-weight: 700;
  font-size: 12px;
  letter-spacing: 0.04em;
  color: var(--login-accent-deep);
  background: rgba(15, 118, 110, 0.1);
}

.capability__body h3 {
  margin: 0 0 2px;
  font-size: 15px;
  font-weight: 700;
  color: var(--login-ink);
}

.capability__body p {
  margin: 0;
  font-size: 13px;
  line-height: 1.5;
  color: rgba(21, 32, 28, 0.68);
}

.login-hero__foot {
  margin: 18px 0 0;
  font-size: 12px;
  letter-spacing: 0.04em;
  color: rgba(21, 32, 28, 0.5);
  animation: login-rise 0.8s ease 0.24s both;
}

.login-panel {
  animation: login-rise 0.75s ease 0.1s both;
}

.login-card {
  border: 1px solid rgba(255, 255, 255, 0.7);
  border-radius: 20px;
  background: var(--login-paper);
  backdrop-filter: blur(16px);
  box-shadow:
    0 1px 0 rgba(255, 255, 255, 0.8) inset,
    0 24px 48px rgba(21, 32, 28, 0.1);
}

.login-card :deep(.el-card__body) {
  padding: 36px 32px 28px;
}

.login-card__header h2 {
  margin: 0;
  font-family: var(--login-display);
  font-size: 1.65rem;
  font-weight: 700;
  letter-spacing: -0.02em;
  color: var(--login-ink);
}

.login-card__header p {
  margin: 8px 0 0;
  font-size: 14px;
  line-height: 1.55;
  color: rgba(21, 32, 28, 0.65);
}

.login-form {
  margin-top: 22px;
}

.login-form :deep(.el-form-item__label) {
  color: var(--login-ink-soft);
  font-weight: 600;
}

.login-form :deep(.el-input__wrapper) {
  border-radius: 10px;
  box-shadow: 0 0 0 1px var(--login-line) inset;
  background: rgba(255, 255, 255, 0.9);
}

.login-form :deep(.el-input__wrapper.is-focus) {
  box-shadow: 0 0 0 1px var(--login-accent) inset !important;
}

.login-form__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
}

.login-error {
  margin-bottom: 12px;
}

.field-hint {
  margin: 6px 0 0;
  color: rgba(21, 32, 28, 0.5);
  font-size: 12px;
}

.login-submit {
  width: 100%;
  margin-top: 4px;
  height: 42px;
  border: none;
  border-radius: 11px;
  font-weight: 700;
  background: linear-gradient(135deg, var(--login-accent) 0%, var(--login-ink) 100%);
}

.login-submit:hover,
.login-submit:focus {
  background: linear-gradient(135deg, #12857c 0%, #1a2c26 100%);
}

.login-guest {
  width: 100%;
  margin-top: 12px;
  height: 40px;
  border-radius: 11px;
}

.face-login-panel {
  display: flex;
  flex-direction: column;
  gap: 12px;
  height: 100%;
  min-height: 0;
}

.face-login-panel__lead {
  margin: 0;
  color: rgba(21, 32, 28, 0.62);
  font-size: 14px;
}

.face-login-panel__meta {
  display: flex;
  flex-direction: column;
  gap: 10px;
  flex-shrink: 0;
}

.face-remember {
  margin: 0;
}

.login-switch {
  margin: 18px 0 0;
  text-align: center;
  font-size: 13px;
  color: rgba(21, 32, 28, 0.62);
}

@keyframes login-rise {
  from {
    opacity: 0;
    transform: translateY(14px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

@media (max-width: 900px) {
  .login-shell {
    width: min(520px, calc(100% - 28px));
    grid-template-columns: 1fr;
    gap: 28px;
    padding: 28px 0 40px;
    align-content: start;
  }

  .login-hero__capabilities {
    display: none;
  }

  .login-hero__blurb {
    margin-bottom: 0;
  }

  .login-hero__foot {
    display: none;
  }

  .login-hero__titles h1 {
    font-size: 2.2rem;
  }

  .login-card :deep(.el-card__body) {
    padding: 28px 22px 22px;
  }
}
</style>

<style>
/* el-dialog 挂到 body，需非 scoped */
.face-login-dialog.el-dialog {
  width: 70vw !important;
  height: 92vh;
  max-width: 70vw;
  max-height: 92vh;
  margin: 0 auto !important;
  display: flex;
  flex-direction: column;
  border-radius: 18px;
  overflow: hidden;
}

.face-login-dialog .el-dialog__header {
  flex-shrink: 0;
  margin-right: 0;
  padding: 16px 22px 8px;
}

.face-login-dialog .el-dialog__body {
  flex: 1;
  min-height: 0;
  overflow-x: hidden;
  overflow-y: auto;
  padding: 6px 22px 10px;
  display: flex;
  flex-direction: column;
}

.face-login-dialog .el-dialog__footer {
  flex-shrink: 0;
  padding: 8px 22px 16px;
}

.face-login-dialog .face-login-panel {
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
}

.face-login-dialog .face-capture {
  flex: 1;
  min-height: min(68vh, 720px);
}

.face-login-dialog .face-login-panel__lead,
.face-login-dialog .face-login-panel__meta {
  flex-shrink: 0;
}

@media (max-width: 900px) {
  .face-login-dialog.el-dialog {
    width: 94vw !important;
    height: 94vh;
    max-width: 94vw;
    max-height: 94vh;
  }

  .face-login-dialog .face-capture {
    min-height: min(58vh, 520px);
  }
}
</style>
