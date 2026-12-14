export interface CmsBanner {
    title: string | null;
    subtitle: string | null;
    backgroundImage: string | null;
    buttonText: string | null;
    buttonLink: string | null;
}


export interface CmsBlock {
    index: number;

    // 例如：
    // 3
    // 3/0
    // 3/1
    path: string;

    type:
        | 'text'
        | 'html'
        | 'quote'
        | 'separator'
        | 'image'
        | 'audio'
        | 'video'
        | 'pageReference'
        | 'postReference'
        | 'columns'
        | 'gallery';

    content?: string | null;

    author?: string | null;

    url?: string | null;

    mediaId?: string | null;

    referenceId?: string | null;

    items?: CmsBlock[];
}


export interface CmsPage {
    id: string;
    title: string;
    slug: string;

    banner: CmsBanner;

    blocks: CmsBlock[];
}