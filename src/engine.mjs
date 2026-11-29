import {
  AUDIENCES, CASES, CASE_BY_ID, CATEGORY_BY_ID, DURATIONS, MODES, SCENES, SCENE_BY_ID,
  SOURCES, TEMPLATES, TEMPLATE_BY_ID,
} from './data.mjs';

const sceneMatchers = [
  ['class', /班会|课堂|开学|学生|年级|初中|高中|小学/],
  ['community', /社区|街道|居民|老人|老年|宣传摊位/],
  ['work', /企业|员工|职场|公司|会议室|财务/],
  ['home', /家长会|家庭|亲子|和孩子|家人/],
  ['media', /公众号|线上|传播|短视频/],
];

const audienceMatchers = [
  ['小学生', /小学|少先队/],
  ['中学生', /初中|初[一二三]|高中|高[一二三]|中学生|青少年/],
  ['大学生', /大学|高校|大[一二三四]/],
  ['老年人', /老年|老人|退休|爷爷|奶奶/],
  ['企业员工', /员工|职场|公司|企业/],
  ['家长和孩子', /家长|亲子|和孩子/],
  ['社区居民', /社区|居民/],
];

export function analyzeInput(input, fallbackScene = 'class') {
  const text = String(input ?? '').slice(0, 6000).normalize('NFKC');
  const compact = text.toLowerCase().replace(/\s+/g, '');
  const sceneId = sceneMatchers.find(([, pattern]) => pattern.test(text))?.[0] ?? fallbackScene;
  const scene = SCENE_BY_ID[sceneId] ?? SCENES[0];
  const audience = audienceMatchers.find(([, pattern]) => pattern.test(text))?.[0] ?? scene.audience;
  const durationText = text.match(/(10|[35三五十])\s*(?:分钟|分\b|min)/i)?.[1];
  const duration = Number(({ 三: 3, 五: 5, 十: 10 })[durationText] ?? durationText ?? 5);
  const modeId = /抢答|分组|举手|全班/.test(text) ? 'group' : /投屏|大屏/.test(text) ? 'present' : 'solo';
  const matches = CASES.map(card => {
    const name = card.name.toLowerCase().replace(/\s+/g, '');
    const score = (compact.includes(name) ? 16 : 0) + card.keywords.reduce((sum, word) =>
      sum + (compact.includes(word.toLowerCase()) ? word.length + 1 : 0), 0);
    return { card, score };
  }).filter(item => item.score > 0).sort((a, b) => b.score - a.score ||
    Number(b.card.audiences.includes(audience)) - Number(a.card.audiences.includes(audience)));
  return { sceneId: scene.id, audience, duration, modeId, matches: matches.slice(0, 4).map(item => item.card.id) };
}

export function recommendedTemplates(card, modeId = 'solo') {
  if (!card) return TEMPLATES.slice(0, 3);
  const priority = card.id === 'ai-face' || card.id === 'ai-voice' ? 'ai'
    : card.category === 'shopping' ? 'clues'
    : card.category === 'family' || card.id === 'police' ? 'call'
    : card.category === 'digital' ? 'clues' : 'chat';
  const suitable = TEMPLATES.filter(item => item.suited.includes(card.category)).map(item => item.id);
  const ids = [...new Set([modeId === 'group' ? 'quiz' : priority, priority, ...suitable, 'quiz'])];
  return ids.slice(0, 3).map(id => TEMPLATE_BY_ID[id]);
}

export function validatePublicText(value, max = 90) {
  if (typeof value !== 'string') return '';
  const text = value.normalize('NFKC').replace(/[\u0000-\u001F\u007F]/g, ' ').trim().slice(0, max);
  if (/(?:https?:\/\/|www\.|@[\w.-]+|\b\d{6,}\b|\d{7,}|[A-Za-z0-9-]+\.(?:com|cn|net|org|app|xyz)\b|<[^>]+>|收款码|银行卡号\s*[:：]|身份证号\s*[:：])/i.test(text)) {
    throw new Error('自定义文字请移除链接、号码、账号和个人信息。');
  }
  return text;
}

export function cleanConfig(input) {
  if (!input || typeof input !== 'object' || !Object.hasOwn(CASE_BY_ID, input.caseId)) throw new Error('请选择图鉴里的骗局。');
  if (!Object.hasOwn(TEMPLATE_BY_ID, input.templateId)) throw new Error('请选择可用的玩法。');
  const scene = Object.hasOwn(SCENE_BY_ID, input.sceneId) ? SCENE_BY_ID[input.sceneId] : SCENES[0];
  const title = validatePublicText(input.title, 48);
  const edits = {};
  const variants = {};
  for (let slot = 0; slot < 6; slot++) {
    const edit = validatePublicText(input.edits?.[slot], 100);
    if (edit) edits[slot] = edit;
    const v = input.variants?.[slot];
    if (Number.isInteger(v) && v > 0 && v <= 100) variants[slot] = v;
  }
  return {
    caseId: input.caseId, templateId: input.templateId, sceneId: scene.id,
    audience: AUDIENCES.includes(input.audience) ? input.audience : scene.audience,
    duration: DURATIONS.includes(input.duration) ? input.duration : 5,
    modeId: MODES.some(mode => mode.id === input.modeId) ? input.modeId : 'solo',
    seed: Number.isInteger(input.seed) ? input.seed >>> 0 : 20261128,
    title, edits, variants,
  };
}

function shuffle(items, seed) {
  const result = [...items];
  let random = seed >>> 0 || 1;
  for (let i = result.length - 1; i > 0; i--) {
    random = (Math.imul(random, 1664525) + 1013904223) >>> 0;
    const other = random % (i + 1);
    [result[i], result[other]] = [result[other], result[i]];
  }
  return result;
}

const emotionCopy = {
  '慌张': ['对方就是想把你吓慌，好让你来不及细想', '你越慌，越容易跟着对方的节奏走'],
  '害怕': ['对方就是在吓你，好让你顾不上分辨真假', '一害怕，人就容易只想着赶快把事情解决'],
  '不敢拒绝': ['对方摆出一副不容商量的样子，就是想让你不敢说“不”', '对方越像在发号施令，你越要给自己一点时间'],
  '相信对方': ['对方借着你的信任催你行动，就是不想让你再确认', '越是熟悉的人设，越容易让人放下戒心'],
  '怕自己落下': ['对方故意营造“大家都做了”的感觉，催你跟着行动', '看到别人都在做，你可能会怕自己落下'],
  '觉得捡了便宜': ['对方先让你觉得占到了便宜，再催你赶快行动', '一看到便宜，人就容易忽略那些不对劲的地方'],
  '想赚一笔': ['对方拿赚钱的机会吊着你，不想让你停下来细看', '越想抓住赚钱的机会，越容易忽略眼前的坑'],
  '不好意思扫兴': ['对方拿群里的气氛推着你走，让你不好意思拒绝', '怕扫大家的兴，也可能让你忽略心里的疑问'],
  '想赶紧赚点钱': ['对方抓住你想赚钱的心情，故意把事情说得又快又简单', '越想赶紧赚到钱，越要先看看是不是让你倒贴'],
  '担心耽误行程': ['对方拿行程吓你，就是想让你赶紧照做', '一担心赶不上行程，就容易忘了先去原平台看看'],
  '担心以后用不了': ['对方用“马上停用”吓你，逼你从陌生入口操作', '一听说以后用不了，人很容易急着点开链接'],
  '不甘心前面的钱白花': ['对方知道你不甘心前面的钱白花，才会一笔接一笔地催', '已经花出去的钱，最容易让人舍不得停手'],
  '缺钱着急': ['对方抓住你急着用钱的心情，催你先交费', '越急着拿到钱，越要当心“先交钱才能放款”'],
  '想赚快钱': ['对方拿高回报勾着你，就是不想让你冷静下来', '越想赚快钱，越容易被漂亮的收益图带着走'],
  '担心身体': ['对方拿健康问题吓你，再催你当场付款', '一担心身体，人就容易把夸张的承诺当成救命稻草'],
  '想给养老多一份保障': ['对方抓住你对养老的担心，把高回报和床位绑在一起', '越想给以后多一份保障，越要先看清钱交给了谁'],
  '觉得对方很熟悉': ['对方就是在利用这种熟悉感，让你来不及重新确认', '声音和画面越熟悉，越容易让人忘了再打一次电话'],
  '不敢反驳': ['对方故意摆出很权威的样子，让你不敢反驳', '越是不让你质疑的人，越值得先挂断再确认'],
  '想赶紧解决': ['对方知道你想赶紧解决问题，才会催你安装陌生软件', '越想省事，越容易把手机权限交给陌生人'],
};

function emotionLine(emotion, variant = 0) {
  const lines = emotionCopy[emotion] ?? [`对方就是在利用你当时的${emotion}`, `越是${emotion}，越要先停一下`];
  return lines[variant % lines.length];
}

function emotionThought(emotion) {
  const thoughts = {
    '慌张': '你被说得有点慌', '害怕': '你听得有点害怕', '不敢拒绝': '你有点不敢拒绝',
    '相信对方': '你觉得对方应该可信', '怕自己落下': '你怕只有自己没跟上', '觉得捡了便宜': '你觉得这机会挺划算',
    '想赚一笔': '你有点心动，想抓住这次机会', '不好意思扫兴': '你不太好意思给大家泼冷水',
    '想赶紧赚点钱': '你正想赶紧赚点钱', '担心耽误行程': '你担心行程真被耽误', '担心以后用不了': '你怕以后真的用不了',
    '不甘心前面的钱白花': '你不甘心前面的钱就这么白花', '缺钱着急': '你正缺钱，心里很着急',
    '想赚快钱': '你看着高回报有点心动', '担心身体': '你开始担心自己的身体',
    '想给养老多一份保障': '你想给以后多添一份保障', '觉得对方很熟悉': '你觉得声音和画面都很熟悉',
    '不敢反驳': '你被对方说得不太敢反驳', '想赶紧解决': '你只想赶快把问题解决',
  };
  return thoughts[emotion] ?? `你一时有些${emotion}`;
}

function decision(card, slot, seed, variant) {
  const topic = slot % 6;
  const opener = [
    ['突然遇到这种情况，你会先做什么？', '换成是你，这时候会怎么选？', '先别急着回应，你觉得该做什么？'],
    ['哪一点让你觉得不太对劲？', '看到哪一条，你会马上停下来？', '这里面藏着一个破绽，你看出来了吗？'],
    ['你已经停手了，接下来去哪儿确认？', '要确认对方是谁，怎么做更靠谱？', '不信消息里的说法，那该去问谁？'],
    ['对方一直催，你会怎么办？', '越催越慌的时候，怎么让自己慢下来？', '对方不让你多想，你还会继续吗？'],
    ['已经照做了一点，现在怎么补救？', '发现被骗了，眼下最该做什么？', '事情不对劲，接下来怎么办？'],
    ['如果要提醒家人，你最想说哪一句？', '玩完这一局，你最想记住什么？', '朋友遇到同样的事，你会怎么劝他？'],
  ];
  const solutions = [
    [card.steps[0], '先按对方说的做，晚点再查', '看头像和资料挺像真的，应该没事'],
    [card.flags[1], '消息上写着具体时间', '对方说话很客气'],
    [card.steps[1], '直接点消息里发来的入口', '还是打消息里留下的电话问'],
    ['先停一下，给自己一点时间想清楚', '赶紧回复，免得对方一直催', '先看看群里别人怎么说，自己继续等'],
    [card.steps[2], '把聊天删掉，就当没发生过', '继续听对方解释，看看他还会说什么'],
    [`碰到「${card.flags[0]}」，先停手，再自己确认`, '头像看着眼熟，应该可以相信', '钱不多，试一下也没关系'],
  ];
  const choice = solutions[topic].map((label, index) => ({ id: ['safe', 'risk', 'unsure'][index], label }));
  return {
    kind: 'choice', question: opener[topic][variant % 3], choices: shuffle(choice, seed), expected: ['safe'],
    explanation: topic === 1 ? `真正需要留心的是「${card.flags[1]}」。头像、页面做得再像，对方说话再客气，也不能证明他是真的。`
      : topic === 3 ? `${emotionLine(card.emotion, variant)}。先停一下，换个你熟悉的方式确认，心里就有底了。`
      : topic === 0 ? `${card.steps[0]}。先把节奏慢下来，别急着回应。${card.exhibit}`
      : topic === 2 ? `${card.steps[1]}。宁可多花一分钟，也别只用对方给你的联系方式。`
      : topic === 4 ? `${card.steps[2]}。已经做过一点也别慌，尽快找人帮忙，还有机会把损失拦住。`
      : `记住一句就够了：${card.steps[0]}。拿不准的时候，找个信得过的人一起看看。`,
    takeaway: topic >= 4 ? card.steps[2] : card.steps[topic === 2 ? 1 : 0],
  };
}

function clueStage(card, slot, seed, variant) {
  const pair = [slot % 3, (slot + 1 + variant % 2) % 3];
  const markers = [
    { id: 'red-a', label: card.flags[pair[0]], note: '这一步一旦照做，钱或账号就可能出问题。' },
    { id: 'red-b', label: card.flags[pair[1]], note: '一直催你、让你换地方操作，都很可疑。' },
    { id: 'plain-a', label: '消息上写着发送时间', note: '有时间不代表消息是真的。' },
    { id: 'plain-b', label: '头像和页面看起来很熟悉', note: '这些都能照着做，不能只看外表。' },
    { id: 'plain-c', label: '对方一上来很有礼貌', note: '说话客气，不等于身份可靠。' },
  ];
  return {
    kind: 'clues', question: ['找出两个最不对劲的地方', '哪两条一出现，你就该停手了？', '这里有两个坑，你能找出来吗？'][(slot + variant) % 3],
    choices: shuffle(markers, seed), expected: ['red-a', 'red-b'],
    explanation: `问题就出在「${card.flags[pair[0]]}」和「${card.flags[pair[1]]}」。别只看头像和页面像不像，关键要看对方到底让你做什么。`,
    takeaway: card.steps[0],
  };
}

function roundContext(card, index) {
  return [
    card.hook,
    card.exhibit,
    '你先停了下来。现在别再跟着这条消息走，换个自己熟悉的方式确认一下。',
    `你还在确认，对方又催了一遍。${emotionThought(card.emotion)}，一时拿不定主意。`,
    '你已经照着做了一点，但现在觉得不对。还来得及停下，赶紧找人帮忙。',
    `后来，朋友也收到了差不多的${card.channel}，跑来问你该怎么办。`,
  ][index];
}

function evidenceStage(card, seed) {
  const choice = card.steps.map((label, index) => ({ id: String(index), label }));
  const order = shuffle(choice, seed);
  return {
    kind: 'order', question: '这三件事，先做什么、后做什么？',
    choices: order.map(item => item.id).join('') === '012' ? [order[1], order[0], order[2]] : order,
    expected: ['0', '1', '2'], explanation: '先停手，别让损失继续；然后自己找官方客服或熟人确认；最后把聊天和转账记录留好，尽快找平台、银行或警方帮忙。',
    takeaway: card.steps[0],
  };
}

export function buildGame(input) {
  const config = cleanConfig(input);
  const template = TEMPLATE_BY_ID[config.templateId];
  const main = CASE_BY_ID[config.caseId];
  const total = { 3: 3, 5: 4, 10: 6 }[config.duration];
  const related = shuffle(CASES.filter(card => card.id !== main.id && card.category === main.category), config.seed);
  const rounds = Array.from({ length: total }, (_, index) => {
    const variant = config.variants[index] ?? 0;
    const seed = (config.seed + index * 809 + variant * 977) >>> 0;
    const card = template.id === 'blind' && index > 0 ? related[index - 1] ?? main : main;
    let interaction = decision(card, index, seed, variant);
    if (template.id === 'clues' && index < 2) interaction = clueStage(card, index, seed, variant);
    if (template.id === 'evidence' && index % 2 === 0) interaction = evidenceStage(card, seed);
    if (template.id === 'ai' && index === 1) interaction = clueStage(card, index, seed, variant);
    return {
      ...interaction, id: `r${index + 1}`, caseId: card.id, caseName: card.name, channel: card.channel,
      title: ['遇到这件事', '哪里不对劲', '自己确认一下', '对方又在催', '赶紧补救', '提醒身边人'][index],
      context: config.edits[index] || (template.id === 'blind' ? card.hook : roundContext(card, index)),
      alert: card.flags[index % 3], timeLimit: template.id === 'quiz' ? (config.duration === 3 ? 14 : 20) : 0,
      witnesses: [
        { name: '当事人', text: card.hook },
        { name: '当时的情况', text: card.exhibit },
        { name: '怎么确认', text: `别用对方给的联系方式。你可以这样做：${card.steps[1]}。` },
      ],
    };
  });
  return {
    config, case: main, template, rounds,
    name: config.title || `${main.name} · ${template.name}`,
    category: CATEGORY_BY_ID[main.category].label,
    source: SOURCES[main.source],
    requiresReview: Boolean(config.title || Object.keys(config.edits).length),
  };
}

export function assess(round, answer) {
  const accepted = Array.isArray(answer) ? answer : answer ? [answer] : [];
  const sameLength = accepted.length === round.expected.length;
  const correct = sameLength && round.expected.every((item, index) =>
    round.kind === 'order' ? item === accepted[index] : accepted.includes(item));
  const found = round.expected.filter(item => accepted.includes(item)).length;
  const partial = !correct && round.kind === 'clues' && found > 0;
  return { correct, partial, answer: accepted, points: correct ? 100 : partial ? 40 : 0, feedback: round.explanation };
}

export function reportFor(results) {
  const count = results.length;
  const correct = results.filter(result => result.correct).length;
  const score = count ? Math.round(results.reduce((sum, result) => sum + result.points, 0) / count) : 0;
  return {
    count, correct, score,
    rank: score === 100 ? '这波很稳' : score >= 65 ? '已经很警觉了' : '再练一局就会了',
    missing: results.flatMap((result, index) => result.correct ? [] : [index]),
  };
}

export function teachingPack(game) {
  const card = game.case;
  const audience = game.config.audience;
  return {
    name: game.name,
    lesson: `给${audience}准备的 ${game.config.duration} 分钟小游戏`,
    opening: `先看看发生了什么：${card.hook} 别急着回答，想一想，哪一步开始让你觉得不对劲？`,
    flow: [
      '先把情况读一遍，给大家几秒钟自己想想。',
      '选完先听听大家为什么这么选，再看答案。投屏时可以直接举手表决。',
      `结束前记住这一件事就够了：${card.steps[0]}。`,
    ],
    topics: [
      `${emotionThought(card.emotion)}时，怎样才能让自己慢下来？`,
      `为什么看到「${card.flags[0]}」，就该多留个心眼？`,
      '如果朋友已经点了链接、把手机权限给了对方，或者转了钱，你会怎么帮他？',
    ],
    copy: `今天一起玩了「${card.name}」。记住：${card.steps[0]}，再${card.steps[1]}。对方越催，越别急，找个信得过的人一起看看。`,
  };
}
