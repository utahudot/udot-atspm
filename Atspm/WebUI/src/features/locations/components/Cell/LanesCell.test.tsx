import '@testing-library/jest-dom'
import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ComponentProps } from 'react'
import { NavigationProvider } from './CellNavigation'
import { LanesCell } from './LanesCell'

const renderCell = (props: Partial<ComponentProps<typeof LanesCell>> = {}) => {
  const onUpdate = jest.fn()
  const onAddLane = jest.fn()
  render(
    <NavigationProvider>
      <table>
        <tbody>
          <tr>
            <LanesCell
              approachId={1}
              row={0}
              col={0}
              rowCount={1}
              colCount={1}
              value={[]}
              approachLanes={['1', '2', '3']}
              onAddLane={onAddLane}
              onUpdate={onUpdate}
              {...props}
            />
          </tr>
        </tbody>
      </table>
    </NavigationProvider>
  )
  const cell = screen.getByRole('gridcell')
  return { cell, onUpdate, onAddLane }
}

// Selects the cell the way Tab or a click would
const select = (cell: HTMLElement) => act(() => cell.focus())

describe('LanesCell', () => {
  it('shows every lane on the approach', () => {
    renderCell()

    expect(screen.getByText('1')).toBeInTheDocument()
    expect(screen.getByText('2')).toBeInTheDocument()
    expect(screen.getByText('3')).toBeInTheDocument()
  })

  it('turns a lane on or off when it is clicked', async () => {
    const { onUpdate } = renderCell({ value: ['1'] })

    await userEvent.click(screen.getByText('2'))
    expect(onUpdate).toHaveBeenLastCalledWith(['1', '2'])

    await userEvent.click(screen.getByText('1'))
    expect(onUpdate).toHaveBeenLastCalledWith([])
  })

  it('adds a lane when + is clicked', async () => {
    const { onAddLane } = renderCell()

    await userEvent.click(screen.getByTestId('AddIcon'))

    expect(onAddLane).toHaveBeenCalledTimes(1)
  })

  it('turns a lane on or off when its number is pressed', async () => {
    const { cell, onUpdate } = renderCell({ value: ['1'] })
    select(cell)

    await userEvent.keyboard('2')
    expect(onUpdate).toHaveBeenLastCalledWith(['1', '2'])

    await userEvent.keyboard('1')
    expect(onUpdate).toHaveBeenLastCalledWith([])
  })

  it('ignores the number of a lane that is not on the strip', async () => {
    const { cell, onUpdate } = renderCell()
    select(cell)

    await userEvent.keyboard('5')

    expect(onUpdate).not.toHaveBeenCalled()
  })

  it('clears the lanes on Backspace or Delete and adds a lane on +', async () => {
    const { cell, onUpdate, onAddLane } = renderCell({ value: ['1', '2'] })
    select(cell)

    await userEvent.keyboard('{Backspace}')
    expect(onUpdate).toHaveBeenLastCalledWith([])

    await userEvent.keyboard('{Delete}')
    expect(onUpdate).toHaveBeenCalledTimes(2)

    await userEvent.keyboard('+')
    expect(onAddLane).toHaveBeenCalledTimes(1)
  })

  it('moves along the lanes with the arrow keys and toggles with Space or Enter', async () => {
    const { cell, onUpdate } = renderCell()
    select(cell)

    // Enter starts on the first lane
    await userEvent.keyboard('{Enter}')
    await userEvent.keyboard(' ')
    expect(onUpdate).toHaveBeenLastCalledWith(['1'])

    await userEvent.keyboard('{ArrowRight}{ArrowRight}{Enter}')
    expect(onUpdate).toHaveBeenLastCalledWith(['3'])

    await userEvent.keyboard('{ArrowLeft} ')
    expect(onUpdate).toHaveBeenLastCalledWith(['2'])
  })

  it('reaches + after the last lane and stops there', async () => {
    const { cell, onUpdate, onAddLane } = renderCell()
    select(cell)

    await userEvent.keyboard(
      '{Enter}{ArrowRight}{ArrowRight}{ArrowRight}{ArrowRight}{Enter}'
    )

    expect(onAddLane).toHaveBeenCalledTimes(1)
    expect(onUpdate).not.toHaveBeenCalled()
  })

  it('stops highlighting lanes on Escape', async () => {
    const { cell, onUpdate } = renderCell()
    select(cell)

    await userEvent.keyboard('{Enter}{Escape} ')

    expect(onUpdate).not.toHaveBeenCalled()
  })

  it('acts once for a held key', () => {
    const { cell, onUpdate } = renderCell()
    select(cell)

    fireEvent.keyDown(cell, { key: '2' })
    fireEvent.keyDown(cell, { key: '2', repeat: true })

    expect(onUpdate).toHaveBeenCalledTimes(1)
  })

  it('ignores lane keys pressed with Control', () => {
    const { cell, onUpdate, onAddLane } = renderCell()
    select(cell)

    fireEvent.keyDown(cell, { key: '2', ctrlKey: true })
    fireEvent.keyDown(cell, { key: '+', ctrlKey: true })

    expect(onUpdate).not.toHaveBeenCalled()
    expect(onAddLane).not.toHaveBeenCalled()
  })
})
