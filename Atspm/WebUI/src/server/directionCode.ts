const directions = ['NA', 'NB', 'SB', 'EB', 'WB', 'NE', 'NW', 'SE', 'SW']

export function directionCode(value: number | string | null | undefined) {
  return typeof value === 'number' ? directions[value] ?? value : value
}
