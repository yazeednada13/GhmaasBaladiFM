import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { BranchesTab } from './OperationsTabs'

function fakeApi() {
  const sent: { method: string; path: string; body: unknown }[] = []
  const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } })
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (method !== 'GET') {
        sent.push({ method, path, body: JSON.parse(init?.body as string) })
        return Promise.resolve(json({}))
      }
      if (path === '/api/v1/branches') return Promise.resolve(json([{ id: 'b1', name: 'طبربور', city: 'عمّان · دوار الدبابة', code: 'TAB-01', isActive: true, openingHours: '11 ص – 2/3 ص' }]))
      return Promise.resolve(
        json({ generatedAt: '', listenerCount: 1, inSyncCount: 1, medianAbsDriftMs: 20, listeners: [], branches: [{ id: 'b1', code: 'TAB-01', name: 'طبربور', city: null, isActive: true, isOnline: true, devices: 1 }] }),
      )
    }),
  )
  return sent
}

describe('branches tab', () => {
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  it('shows the real branch details and whether it is online', async () => {
    fakeApi()
    render(<BranchesTab canEdit />)
    await screen.findByText('فرع طبربور')
    expect(screen.getByText('11 ص – 2/3 ص')).toBeTruthy()
    await screen.findByText(/أونلاين/)
  })

  it('changes the opening hours and saves them', async () => {
    const sent = fakeApi()
    render(<BranchesTab canEdit />)
    await screen.findByText('فرع طبربور')
    fireEvent.click(screen.getByRole('button', { name: 'تعديل' }))
    fireEvent.change(screen.getByDisplayValue('11 ص – 2/3 ص'), { target: { value: '11 ص – 4 ص' } })
    fireEvent.click(screen.getByRole('button', { name: 'حفظ' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toEqual({ method: 'PUT', path: '/api/v1/branches/b1', body: { name: 'طبربور', city: 'عمّان · دوار الدبابة', code: 'TAB-01', openingHours: '11 ص – 4 ص', isActive: true } })
  })
})
