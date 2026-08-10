<template>
  <div class="waveform" aria-label="audio waveform">
    <span v-for="bar in 32" :key="bar" :style="{ animationDelay: `${bar * 34}ms` }" />
  </div>
</template>
