// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - TimeSpaceEChart.test.ts
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//http://www.apache.org/licenses/LICENSE-2.
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// #endregion
import type { ECharts, EChartsOption } from 'echarts'
import { buildOffsetResetButtons } from './TimeSpaceEChart'
import { createElement } from 'react'
import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import type { GreenStartInfoButton } from '../../renderer/utils/timeSpaceChartGeometry'
import { TimeSpaceGreenStartOverlay } from '../../renderer/components/TimeSpaceChartOverlays'

describe('buildOffsetResetButtons', () => {
  function buildChart() {
    return {
      convertToPixel: () => [50, 60],
      getModel: () => ({
        getComponent: () => ({
          coordinateSystem: {
            getRect: () => ({
              x: 100,
              width: 200,
            }),
          },
        }),
      }),
    } as unknown as ECharts
  }

  it('returns reset buttons only when the offset row is actually modified', () => {
    const option: EChartsOption = {
      series: [
        {
          id: 'Location axis',
          name: 'Location axis',
          type: 'custom',
          data: [
            ['2026-03-20T00:00:00Z', 10, '6192', 'Main', 132, 89, 88, 1],
            ['2026-03-20T00:00:00Z', 20, '7001', 'Main', 132, 93, 93, 0],
            ['2026-03-20T00:00:00Z', 30, '8123', 'Main', 120, 93, 93, 120],
          ],
        },
      ],
    }

    const buttons = buildOffsetResetButtons(buildChart(), option)

    expect(buttons).toHaveLength(3)
    expect(buttons.map((button) => [button.location, button.active])).toEqual([
      ['6192', true],
      ['7001', false],
      ['8123', true],
    ])
  })
})

describe('TimeSpaceGreenStartOverlay', () => {
  const button: GreenStartInfoButton = {
    location: '1001',
    left: 160,
    top: 100,
    userShift: 5,
    greenStarts: [46, 36],
    phases: [
      {
        direction: 'NB',
        phaseNumber: 2,
        planOffset: 30,
        coordinated: true,
        ringAdjustment: 10,
        percentileAdjustment: 6,
      },
      {
        direction: 'SB',
        phaseNumber: 6,
        planOffset: 30,
        coordinated: true,
        ringAdjustment: 0,
        percentileAdjustment: 6,
      },
    ],
  }

  function setup(buttons = [button]) {
    const host = document.createElement('div')
    document.body.appendChild(host)
    const containerRef = { current: host }
    const view = render(
      createElement(TimeSpaceGreenStartOverlay, {
        buttons: buttons,
        containerRef,
      }),
      { container: host }
    )
    return {
      ...view,
      host,
      containerRef,
      trigger: screen.getByRole('button', {
        name: /Show green start calculation/,
      }),
    }
  }

  afterEach(() => {
    document.body.innerHTML = ''
  })

  it('opens by keyboard focus inside the chart container, compares both directions, and closes with Escape', async () => {
    const { host, trigger } = setup()
    fireEvent.focus(trigger)
    const popup = await screen.findByRole('dialog', {
      name: 'Green start calculation for location 1001',
    })
    expect(host.contains(popup)).toBe(true)
    expect(
      within(popup).getByRole('columnheader', { name: 'NB · P2' })
    ).toBeTruthy()
    expect(
      within(popup).getByRole('columnheader', { name: 'SB · P6' })
    ).toBeTruthy()
    expect(
      within(popup).getByRole('row', { name: 'Calculated green start 51s 41s' })
    ).toBeTruthy()
    fireEvent.keyDown(document, { key: 'Escape' })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(trigger.getAttribute('aria-expanded')).toBe('false')
  })

  it('pins on click, updates a visible calculation after dragging, and dismisses outside', async () => {
    const { trigger, rerender, containerRef } = setup()
    fireEvent.click(trigger)
    fireEvent.mouseLeave(trigger)
    rerender(
      createElement(TimeSpaceGreenStartOverlay, {
        buttons: [{ ...button, userShift: -5 }],
        containerRef,
      })
    )
    expect(
      await screen.findByRole('row', { name: 'Calculated green start 41s 31s' })
    ).toBeTruthy()
    fireEvent.pointerDown(document.body)
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('opens on hover and does not leave a popup behind when a location is ignored', async () => {
    const { trigger, rerender, containerRef } = setup()
    fireEvent.mouseEnter(trigger)
    expect(await screen.findByRole('dialog')).toBeTruthy()
    rerender(
      createElement(TimeSpaceGreenStartOverlay, { buttons: [], containerRef })
    )
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('shows unavailable timing instead of a fabricated total and explains non-coordinated phases', async () => {
    const { trigger } = setup([
      {
        ...button,
        userShift: 0,
        greenStarts: [null],
        phases: [
          {
            direction: 'NB',
            phaseNumber: 3,
            planOffset: 30,
            coordinated: false,
            precedingSplits: 56,
            minimumProgrammedTotal: 10,
          },
        ],
      },
    ])
    fireEvent.click(trigger)
    const popup = await screen.findByRole('dialog')
    expect(
      within(popup).getByRole('row', {
        name: 'Calculated green start Unavailable',
      })
    ).toBeTruthy()
    expect(
      within(popup).getByRole('row', {
        name: 'Preceding percentile splits +56s',
      })
    ).toBeTruthy()
    expect(
      within(popup).getByRole('row', { name: 'Minimum programmed total -10s' })
    ).toBeTruthy()
    expect(within(popup).queryByText('Ring adjustment')).toBeNull()
    fireEvent.click(
      within(popup).getByRole('button', {
        name: 'Close green start calculation',
      })
    )
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})
