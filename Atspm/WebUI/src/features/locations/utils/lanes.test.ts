import { getApproachLanes, hasLane, nextLaneNumber, toggleLane } from './lanes'

describe('getApproachLanes', () => {
  it('shows every lane from 1 to the highest one in use', () => {
    expect(getApproachLanes([['2'], ['4']])).toEqual(['1', '2', '3', '4'])
  })

  it('is empty when no detector has a lane', () => {
    expect(getApproachLanes([[], null, undefined])).toEqual([])
  })

  it('treats leading zeros as the same lane', () => {
    expect(getApproachLanes([['07'], ['7']])).toEqual([
      '1',
      '2',
      '3',
      '4',
      '5',
      '6',
      '7',
    ])
  })

  it('shows lanes above 12 only when they are in use', () => {
    expect(getApproachLanes([['3'], ['20'], ['15']])).toEqual([
      '1',
      '2',
      '3',
      '15',
      '20',
    ])
  })

  it('keeps a very long lane number as written', () => {
    expect(getApproachLanes([['123456789012345678901'], ['13']])).toEqual([
      '13',
      '123456789012345678901',
    ])
  })

  it('puts named lanes after the numbered ones, alphabetically, once each', () => {
    expect(
      getApproachLanes([
        ['Bike', '2'],
        ['bike', 'Bay'],
      ])
    ).toEqual(['1', '2', 'Bay', 'Bike'])
  })

  it('treats lane 0 as a named lane, not a number to fill up to', () => {
    expect(getApproachLanes([['0']])).toEqual(['0'])
  })
})

describe('nextLaneNumber', () => {
  it('is the lowest number not on the strip', () => {
    expect(nextLaneNumber([])).toBe('1')
    expect(nextLaneNumber(['1', '2', '3'])).toBe('4')
    expect(nextLaneNumber(['1', '3'])).toBe('2')
  })

  it('ignores named lanes and reads leading zeros as the number', () => {
    expect(nextLaneNumber(['Bike'])).toBe('1')
    expect(nextLaneNumber(['01'])).toBe('2')
  })
})

describe('hasLane', () => {
  it('matches lane numbers by value and named lanes regardless of case', () => {
    expect(hasLane(['07'], '7')).toBe(true)
    expect(hasLane(['Bike'], 'bike')).toBe(true)
    expect(hasLane(['10'], '1')).toBe(false)
    expect(hasLane(null, '1')).toBe(false)
  })
})

describe('toggleLane', () => {
  it('adds a lane at the end', () => {
    expect(toggleLane(['3'], '1')).toEqual(['3', '1'])
  })

  it('removes the lane however it is spelled', () => {
    expect(toggleLane(['07', '2'], '7')).toEqual(['2'])
    expect(toggleLane(['Bike'], 'bike')).toEqual([])
  })
})
