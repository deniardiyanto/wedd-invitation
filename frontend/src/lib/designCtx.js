import { createContext, useContext } from 'react';

/** Pengaturan desain yang dibutuhkan komponen kecil (mis. jenis ornamen). */
export const DesignCtx = createContext({ ornament: 'floral' });
export const useDesign = () => useContext(DesignCtx);
