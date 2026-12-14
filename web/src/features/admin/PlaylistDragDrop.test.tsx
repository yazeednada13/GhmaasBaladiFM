import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { PlaylistsTab } from './LibraryTabs'

const song = (id: string, title: string) => ({ position: 0, trackId: id, title, artist: null, durationMs: 180_000, isActive: true })

/** A fake API for one playlist of three songs; records what the console saves. */
function fakeApi() {
  const saved: unknown[] = []
  const playlist = { id: 'p1', name: 'برنامج اليوم · رايق', description: null, version: 7, totalDurationMs: 540_000, items: [song('a', 'ليل عمّان'), song('b', 'رمل وادي رم'), song('c', 'صاج الصبح')] }
  const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } })
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      if (init?.method === 'PUT') {
        saved.push(JSON.parse(init.body as string))
        return Promise.resolve(new Response(null, { status: 204 }))
      }
      if (path === '/api/v1/playlists') return Promise.resolve(json([{ ...playlist, trackCount: 3, updatedAt: '2026-12-14T00:00:00Z' }]))
      if (path === '/api/v1/playlists/p1') return Promise.resolve(json(playlist))
      return Promise.resolve(json({ items: [], page: 1, pageSize: 100, totalCount: 0 }))
    }),
  )
  return saved
}

const titles = (list: HTMLElement) => within(list).getAllByRole('listitem').map((li) => li.textContent)

/** The playlist's rows once it has loaded. */
async function loadedList() {
  return waitFor(() => {
    const ol = document.querySelector('ol')
    if (ol?.children.length !== 3) throw new Error('playlist not loaded')
    return ol
  })
}

const row = (list: HTMLElement, index: number) => {
  const li = within(list).getAllByRole('listitem')[index]
  if (!li) throw new Error(`no row ${String(index)}`)
  return li
}

describe('playlist drag and drop', () => {
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  it('moves a song by dragging and saves the new order', async () => {
    const saved = fakeApi()
    render(<PlaylistsTab canEdit />)

    const list = await loadedList()
    // Drag "ليل عمّان" from the top and hold it over the last row, as a mouse drag does.
    const dataTransfer = { effectAllowed: '', setData: vi.fn(), getData: vi.fn() }
    fireEvent.dragStart(row(list, 0), { dataTransfer })
    fireEvent.dragOver(row(list, 1), { dataTransfer })
    fireEvent.dragOver(row(list, 2), { dataTransfer })
    fireEvent.drop(row(list, 2), { dataTransfer })
    fireEvent.dragEnd(row(list, 2), { dataTransfer })

    const order = titles(list)
    expect(order[0]).toContain('رمل وادي رم')
    expect(order[1]).toContain('صاج الصبح')
    expect(order[2]).toContain('ليل عمّان')

    fireEvent.click(screen.getByRole('button', { name: 'حفظ الترتيب' }))
    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0]).toEqual({ trackIds: ['b', 'c', 'a'], version: 7 })
  })

  it('does not let a read-only viewer drag', async () => {
    fakeApi()
    render(<PlaylistsTab canEdit={false} />)
    const list = await loadedList()
    expect(within(list).getAllByRole('listitem').map((li) => li.getAttribute('draggable'))).toEqual(['false', 'false', 'false'])
    expect(screen.queryByRole('button', { name: 'حفظ الترتيب' })).toBeNull()
  })
})
