/** The real Ghmaas Baladi branches (all in Amman), as supplied by the restaurant. */
export interface BranchInfo {
  code: string
  name: string
  address: string
  hours: string
  rating: number
  highlights: string[]
}

export const BRANCHES: BranchInfo[] = [
  {
    code: 'TAB-01',
    name: 'طبربور',
    address: 'دوار الدبابة',
    hours: '11 ص – 2/3 ص',
    rating: 4.7,
    highlights: ['الفرع الأكبر', 'جلسات عائلية', 'بار وأراجيل'],
  },
  {
    code: 'MKH-01',
    name: 'شارع مكة',
    address: 'مجمع الداوود',
    hours: '10 ص – 2/3 ص',
    rating: 4.4,
    highlights: ['مواقف متوفرة', 'خدمة سريعة'],
  },
  {
    code: 'MAD-01',
    name: 'المدينة المنورة',
    address: 'شارع المدينة المنورة',
    hours: '12 م – 6 ص',
    rating: 4.4,
    highlights: ['مفتوح حتى الفجر'],
  },
]

export const branchByCode = (code: string | null) => BRANCHES.find((b) => b.code === code?.toUpperCase())
