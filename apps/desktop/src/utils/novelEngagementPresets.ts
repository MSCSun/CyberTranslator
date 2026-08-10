/** 1=男频 2=女频 其他=通用 */
export function normalizeAudienceGender(audienceGender: number): number {
  if (audienceGender === 1 || audienceGender === 2) return audienceGender;
  return 3;
}

export function getAudienceLabel(audienceGender: number): string {
  if (audienceGender === 1) return '男频';
  if (audienceGender === 2) return '女频';
  return '通用';
}

export function buildPolishEngagementPreset(audienceGender: number, shortStory = false): string {
  const pacing = shortStory ? '每 300~500 字' : '每 600~800 字';
  const opening = shortStory ? '前 150 字' : '开篇 200~300 字';
  const audience = getAudienceLabel(audienceGender);
  const focus =
    audienceGender === 1
      ? '逆袭打脸/实力碾压/反派吃瘪；压抑写具体羞辱与资源被夺，释放写当众逆转或底牌兑现。'
      : audienceGender === 2
        ? '情感张力/虐后甜/被偏爱护短/女主反杀；压抑写误解与委屈细节，释放写关系转折或尊严 reclaimed。'
        : '逆袭或情感释放均可；每章至少一轮让读者替主角「松一口气或拍案」的具体事件。';

  return `【爽点强化润色 · ${audience}】
1. ${opening}内：主角具体困境 + 让读者代入的憋屈/不安细节；尽快给出第一次小释放或强悬念。
2. 全文至少 2 轮「压抑→释放」；${pacing} 推进一个爽点或强悬念节拍。
3. ${focus}
4. 视角贴近主角：删全知旁白，情绪改身体反应（喉紧、手抖、耳根热）；对话删寒暄，每句施压或反击。
5. 章末用未完成的具体动作/危机卡住，禁止感叹句总结。`;
}
