import { describeSaveFailure } from './saveMessage'

describe('describeSaveFailure', () => {
  it('points to the rows when every change was refused', () => {
    expect(
      describeSaveFailure({
        savedCount: 0,
        refusedCount: 2,
        missingLabels: [],
      })
    ).toBe('Nothing was saved. See the errors on each setting.')
  })

  it('says some changes were not saved when others were', () => {
    expect(
      describeSaveFailure({
        savedCount: 1,
        refusedCount: 1,
        missingLabels: [],
      })
    ).toBe("Some changes weren't saved. See the errors on each setting.")
  })

  it('names a setting the server no longer has, without pointing to a row', () => {
    expect(
      describeSaveFailure({
        savedCount: 0,
        refusedCount: 0,
        missingLabels: ['AM Start Hour'],
      })
    ).toBe('Nothing was saved. AM Start Hour no longer exists.')
  })

  it('names several missing settings after the refused ones', () => {
    expect(
      describeSaveFailure({
        savedCount: 3,
        refusedCount: 1,
        missingLabels: ['AM Start Hour', 'Sort Errors By'],
      })
    ).toBe(
      "Some changes weren't saved. See the errors on each setting. AM Start Hour, Sort Errors By no longer exist."
    )
  })
})
