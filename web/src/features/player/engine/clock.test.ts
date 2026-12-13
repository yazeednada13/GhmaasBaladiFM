import { describe, expect, it } from 'vitest'
import { estimateClock } from './clock'

describe('estimateClock', () => {
  it('keeps the sample with the smallest round trip', async () => {
    let local = 1_000
    const rtts = [400, 40, 200]
    const trueOffset = 5_000
    let i = 0
    const source = () => {
      const rtt = rtts[i++ % rtts.length] ?? 0
      local += rtt / 2
      const server = local + trueOffset
      local += rtt / 2
      return Promise.resolve(server)
    }

    const estimate = await estimateClock(3, source, () => local)

    expect(estimate.rttMs).toBe(40)
    expect(estimate.offsetMs).toBeCloseTo(trueOffset, 5)
  })
})
