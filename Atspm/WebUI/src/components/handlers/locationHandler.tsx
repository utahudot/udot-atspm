import { Location } from '@/features/locations/types'

export interface LocationHandler {
  location: Location | null
  changeLocation(location: Location | null): void
}
