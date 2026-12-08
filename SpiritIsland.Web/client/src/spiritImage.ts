import { resourceName } from './images';

/** The picture of a spirit (artwork/spirits/spirit_<resource name>.jpg). A spirit with no picture just shows none. */
export const spiritImageUrl = (spiritName: string) => `/img/spirits/spirit_${resourceName(spiritName)}.jpg`;
