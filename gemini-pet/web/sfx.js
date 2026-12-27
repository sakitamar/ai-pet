// 桌宠音效引擎：按姿态 / 精灵图 / 互动事件播放 characters/<id>/sfx/ 下的音效，带冷却防刷屏、频道互斥与全局音量控制。
// UMD 写法方便 Node 单元测试与浏览器实测共用。
;(function (root) {
  const CORE_PRELOAD = [
    'click_bounce', 'drag', 'impact', 'pat_wave', 'pat_shy', 'pat_jump', 'pat_tickle',
    'pout', 'coaxed', 'forgiven', 'happy', 'oops', 'surprised', 'asking', 'bonk', 'getup', 'wake',
  ]

  function clipFromUrl(url) {
    if (!url || typeof url !== 'string') return null
    try {
      return decodeURIComponent(url.split('?')[0].split('/').pop()).replace(/\.[^.]+$/, '')
    } catch {
      return null
    }
  }

  class ClaudiaSfx {
    constructor(opts = {}) {
      this.enabled = true
      this.volume = 0.7
      this.workEnabled = true
      this.hidden = false
      this.urls = Object.create(null)
      this.rules = Object.create(null)
      this.buffers = new Map()       // url -> AudioBuffer
      this.loading = new Map()       // url -> Promise<AudioBuffer|null>
      this.lastPlayed = new Map()    // trackKey -> timestamp ms
      this.manualQueue = new Map()   // pose -> expiry timestamp ms
      this.active = { pose: null, fx: null }
      this.suppressedUntil = 0
      this.history = []              // 最近播放记录（调试与自动化验证）
      this.onPlay = typeof opts.onPlay === 'function' ? opts.onPlay : null
      this.now = typeof opts.now === 'function' ? opts.now : () => Date.now()
      this.fetcher = opts.fetcher || (typeof fetch === 'function' ? (u) => fetch(u) : null)
      this.createAudio = opts.createAudio || (typeof Audio !== 'undefined' ? (u) => new Audio(u) : null)
      this.ctx = opts.context || null
      this.master = null
    }

    ensureContext() {
      if (this.ctx) {
        if (this.ctx.state === 'suspended' && typeof this.ctx.resume === 'function') {
          try { this.ctx.resume().catch(() => {}) } catch {}
        }
        return this.ctx
      }
      const Ctx = root.AudioContext || root.webkitAudioContext
      if (!Ctx) return null
      try {
        this.ctx = new Ctx()
        this.master = this.ctx.createGain ? this.ctx.createGain() : null
        if (this.master) {
          this.master.gain.value = this.enabled ? this.volume : 0
          this.master.connect(this.ctx.destination)
        }
        if (this.ctx.state === 'suspended' && typeof this.ctx.resume === 'function') {
          this.ctx.resume().catch(() => {})
        }
      } catch {
        this.ctx = null
        this.master = null
      }
      return this.ctx
    }

    unlock() {
      const ctx = this.ensureContext()
      if (ctx?.state === 'suspended' && typeof ctx.resume === 'function') {
        try { ctx.resume().catch(() => {}) } catch {}
      }
    }

    configure(settings) {
      if (!settings || typeof settings !== 'object') return
      if (typeof settings.soundEnabled === 'boolean') this.enabled = settings.soundEnabled
      if (typeof settings.soundVolume === 'number' && Number.isFinite(settings.soundVolume)) {
        this.volume = Math.max(0, Math.min(1, settings.soundVolume))
      }
      if (typeof settings.soundWork === 'boolean') this.workEnabled = settings.soundWork
      if (this.master?.gain && this.ctx) {
        const target = this.enabled ? this.volume : 0
        try { this.master.gain.setTargetAtTime(target, this.ctx.currentTime, 0.02) }
        catch { this.master.gain.value = target }
      }
      if (!this.enabled) this.stopAll(40)
    }

    setHidden(hidden) {
      this.hidden = !!hidden
      if (this.hidden) this.stopAll(40)
    }

    setCharacter(charInfo) {
      this.stopAll(50)
      this.urls = Object.create(null)
      this.rules = Object.create(null)
      this.buffers.clear()
      this.loading.clear()
      this.lastPlayed.clear()
      this.manualQueue.clear()
      if (charInfo?.sfx && typeof charInfo.sfx === 'object') Object.assign(this.urls, charInfo.sfx)
      if (charInfo?.sounds && typeof charInfo.sounds === 'object') Object.assign(this.rules, charInfo.sounds)
      this.preloadCore()
    }

    preloadCore() {
      if (!this.enabled || !this.fetcher) return
      for (const stem of CORE_PRELOAD) {
        const url = this.urls[stem]
        if (url && /^https?:/i.test(url)) this.loadBuffer(url)
      }
    }

    allowManual(key, ttlMs = 1500) {
      if (!key) return
      this.manualQueue.set(key, this.now() + ttlMs)
    }

    consumeManual(key) {
      if (!key) return false
      const exp = this.manualQueue.get(key)
      if (!exp) return false
      this.manualQueue.delete(key)
      return exp >= this.now()
    }

    suppressImpact(ms = 220) {
      this.suppressedUntil = Math.max(this.suppressedUntil, this.now() + ms)
    }

    resolve(key, clipName = null) {
      let rule
      if (clipName && Object.prototype.hasOwnProperty.call(this.rules, clipName)) {
        rule = this.rules[clipName]
      } else if (key && Object.prototype.hasOwnProperty.call(this.rules, key)) {
        rule = this.rules[key]
      } else if (clipName && this.urls[clipName]) {
        rule = { clip: clipName, category: 'interact', vol: 0.75, cooldown: 300 }
      } else if (key && this.urls[key]) {
        rule = { clip: key, category: 'interact', vol: 0.75, cooldown: 300 }
      } else {
        return null
      }
      if (!rule) return null
      const norm = typeof rule === 'string' ? { clip: rule } : rule
      const stem = norm.clip
      const url = this.urls[stem]
      if (!url) return null
      return {
        stem,
        url,
        category: norm.category || 'interact',
        vol: typeof norm.vol === 'number' ? Math.max(0, Math.min(1.5, norm.vol)) : 0.75,
        cooldown: typeof norm.cooldown === 'number' ? Math.max(0, norm.cooldown) : 250,
      }
    }

    canPlay(resolved, opts = {}) {
      if (!resolved) return false
      if (this.hidden && !opts.preview) return false
      if (!this.enabled && !opts.preview) return false
      if (this.volume <= 0.001 && !opts.preview) return false
      const manual = !!opts.manual || !!opts.force
      if (resolved.category === 'work' && !this.workEnabled && !manual) return false
      if (resolved.stem === 'impact' && this.now() < this.suppressedUntil) return false
      if (!manual && !opts.preview && resolved.cooldown > 0) {
        const trackKey = opts.cooldownKey || resolved.stem
        const prev = this.lastPlayed.get(trackKey) || 0
        if (this.now() - prev < resolved.cooldown) return false
      }
      return true
    }

    playPose(pose, clipName = null, opts = {}) {
      if (pose === 'idle') {
        if (!opts.keepPoseAudio) this.stopChannel('pose', 90)
        return false
      }
      const manual = !!opts.manual || this.consumeManual(pose)
      const nextOpts = manual ? { ...opts, manual: true } : opts
      const resolved = this.resolve(pose, clipName)
      return this.trigger(resolved, 'pose', nextOpts)
    }

    playEvent(eventName, opts = {}) {
      const manual = !!opts.manual || this.consumeManual(eventName)
      const nextOpts = manual ? { ...opts, manual: true } : opts
      const resolved = this.resolve(eventName, null)
      return this.trigger(resolved, opts.channel || 'fx', nextOpts)
    }

    preview(stemOrPose = 'pat_wave') {
      const resolved = this.resolve(stemOrPose) || (this.urls[stemOrPose] ? {
        stem: stemOrPose, url: this.urls[stemOrPose], category: 'interact', vol: 0.85, cooldown: 0,
      } : null)
      if (!resolved) return false
      const gainScale = this.volume > 0.05 ? 1 : 0.5
      return this.trigger(resolved, 'fx', { preview: true, gainScale, cooldown: 0 })
    }

    trigger(resolved, channel, opts = {}) {
      if (!this.canPlay(resolved, opts)) return false
      const trackKey = opts.cooldownKey || resolved.stem
      this.lastPlayed.set(trackKey, this.now())
      if (resolved.stem === 'bonk') this.suppressImpact(220)

      const gainScale = typeof opts.gainScale === 'number' ? Math.max(0, Math.min(1.5, opts.gainScale)) : 1
      const effVol = opts.preview
        ? Math.max(0.15, this.volume) * resolved.vol * gainScale
        : resolved.vol * gainScale

      const record = {
        stem: resolved.stem,
        url: resolved.url,
        channel,
        category: resolved.category,
        vol: Number(effVol.toFixed(3)),
        at: this.now(),
      }
      this.history.push(record)
      if (this.history.length > 64) this.history.shift()
      if (this.onPlay) {
        try { this.onPlay(record) } catch {}
      }

      this.playBackend(resolved.url, channel, resolved.vol * gainScale, opts)
      return true
    }

    async loadBuffer(url) {
      if (this.buffers.has(url)) return this.buffers.get(url)
      if (this.loading.has(url)) return this.loading.get(url)
      if (!this.fetcher || !/^https?:/i.test(url)) return null
      const ctx = this.ensureContext()
      if (!ctx || typeof ctx.decodeAudioData !== 'function') return null

      const p = (async () => {
        try {
          const resp = await this.fetcher(url)
          if (!resp || !resp.ok) return null
          const arr = await resp.arrayBuffer()
          const buf = await ctx.decodeAudioData(arr)
          if (buf) this.buffers.set(url, buf)
          return buf || null
        } catch {
          return null
        } finally {
          this.loading.delete(url)
        }
      })()
      this.loading.set(url, p)
      return p
    }

    playBackend(url, channel, relVol, opts = {}) {
      if (/^https?:/i.test(url) && this.fetcher) {
        const ctx = this.ensureContext()
        if (ctx) {
          const cached = this.buffers.get(url)
          if (cached) {
            this.playWebAudio(cached, channel, relVol, opts)
            return
          }
          const gen = (this.active[channel]?.gen || 0) + 1
          this.stopChannel(channel, 60)
          const marker = { gen, pending: true }
          this.active[channel] = marker
          this.loadBuffer(url).then((buf) => {
            if (!buf || this.active[channel] !== marker || this.hidden) return
            if (!this.enabled && !opts.preview) return
            this.playWebAudio(buf, channel, relVol, opts, gen)
          }).catch(() => {})
          return
        }
      }
      this.playHtmlAudio(url, channel, relVol, opts)
    }

    playWebAudio(buf, channel, relVol, opts = {}, genOverride = null) {
      const ctx = this.ensureContext()
      if (!ctx || !ctx.createBufferSource || !ctx.createGain) return
      try {
        const gen = genOverride || ((this.active[channel]?.gen || 0) + 1)
        this.stopChannel(channel, 60)
        const src = ctx.createBufferSource()
        src.buffer = buf
        const gainNode = ctx.createGain()
        gainNode.gain.value = Math.max(0, Math.min(1.5, relVol))
        src.connect(gainNode)
        const forceAudiblePreview = !!opts.preview && (!this.enabled || this.volume <= 0.05)
        if (this.master && !forceAudiblePreview) {
          gainNode.connect(this.master)
        } else {
          const previewMaster = ctx.createGain()
          previewMaster.gain.value = forceAudiblePreview ? Math.max(0.25, this.volume) : (this.enabled ? this.volume : 0)
          gainNode.connect(previewMaster)
          previewMaster.connect(ctx.destination)
        }
        const entry = {
          gen,
          stop: (fadeMs = 60) => {
            try {
              const t = ctx.currentTime
              gainNode.gain.setValueAtTime(gainNode.gain.value, t)
              gainNode.gain.linearRampToValueAtTime(0, t + Math.max(0.01, fadeMs / 1000))
              src.stop(t + Math.max(0.02, fadeMs / 1000 + 0.01))
            } catch {
              try { src.stop() } catch {}
            }
          },
        }
        this.active[channel] = entry
        src.onended = () => { if (this.active[channel] === entry) this.active[channel] = null }
        src.start()
      } catch {}
    }

    playHtmlAudio(url, channel, relVol, opts = {}) {
      if (!this.createAudio) return
      try {
        const gen = (this.active[channel]?.gen || 0) + 1
        this.stopChannel(channel, 40)
        const audio = this.createAudio(url)
        const masterVol = opts.preview ? Math.max(0.25, this.volume) : (this.enabled ? this.volume : 0)
        audio.volume = Math.max(0, Math.min(1, masterVol * relVol))
        const entry = {
          gen,
          stop: () => {
            try { audio.pause(); audio.currentTime = 0 } catch {}
          },
        }
        this.active[channel] = entry
        if (typeof audio.addEventListener === 'function') {
          audio.addEventListener('ended', () => { if (this.active[channel] === entry) this.active[channel] = null }, { once: true })
        }
        const res = audio.play?.()
        if (res && typeof res.catch === 'function') res.catch(() => {})
      } catch {}
    }

    stopChannel(channel, fadeMs = 60) {
      const cur = this.active[channel]
      this.active[channel] = null
      if (cur && typeof cur.stop === 'function') {
        try { cur.stop(fadeMs) } catch {}
      }
    }

    stopAll(fadeMs = 50) {
      this.stopChannel('pose', fadeMs)
      this.stopChannel('fx', fadeMs)
    }
  }

  ClaudiaSfx.clipFromUrl = clipFromUrl
  ClaudiaSfx.CORE_PRELOAD = CORE_PRELOAD
  root.ClaudiaSfx = ClaudiaSfx
  if (typeof module !== 'undefined') module.exports = ClaudiaSfx
})(typeof window !== 'undefined' ? window : globalThis)
