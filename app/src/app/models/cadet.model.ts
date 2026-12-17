export interface CadetQualification {
  id: number;
  cadetId: number;
  name: string;
  dateAwarded: string | null;
  dateExpires: string | null;
}

export interface WeaponsHandlingTest {
  id: number;
  cadetId: number;
  category: string;
  date: string | null;
  expires: string | null;
  awardedBy: string;
  revoked: string;
  revokedBy: string;
}

export interface Cadet {
  id: number;
  firstname: string;
  surname: string;
  rank: string;
  birthday: string | null;
  classification: string;
  flight: string;
  cin: string;
  qualifications: CadetQualification[];
  weaponsHandlingTests: WeaponsHandlingTest[];
}
